using Microsoft.EntityFrameworkCore;
using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Social.Eventing;
using Sellevate.Social.Features.Chat.Constants;
using Sellevate.Social.Features.Chat.Models;
using Sellevate.Social.Features.Chat.Services.Abstract;
using Sellevate.Social.Infrastructure.Data;
using Sellevate.Social.Infrastructure.Identity;

namespace Sellevate.Social.Features.Chat.Services.Implementation;

/// <summary>
/// A message or a read watermark is durable before Notification runs. Failed calls leave the
/// original Mongo document available for reconciliation when a participant returns. Notification
/// deduplicates by the original chat/message ID, including a retry after a failed acknowledgment.
/// </summary>
internal sealed class ChatNotificationDelivery(
    IChatConversationRepository conversations,
    SocialDbContext database,
    ISocialEventPublisher publisher,
    [FromKeyedServices(PersonalFriendScopeAttribute.StorageKey)] ITenantContext storage,
    IMonolithActivation activation,
    IIdentityDirectory directory,
    ILogger<ChatNotificationDelivery> logger)
{
    private const int MaxRetriesPerRequest = 10;

    /// <summary>
    /// Platform mode permits broader reads. It never authorizes writing another tenant's receipts.
    /// </summary>
    public async Task ReconcileAsync(
        IEnumerable<ChatConversation> items, Guid viewerId, CancellationToken cancellationToken)
    {
        var remaining = MaxRetriesPerRequest;
        var untilUtc = DateTime.UtcNow;
        var fromUtc = SocialNotificationRecovery.ReplayFromUtc(activation.SinceUtc, untilUtc);
        IdentityRoster? roster = null;
        foreach (var chat in items)
        {
            if (storage.OrganizationId != chat.OrganizationId || !chat.ParticipantIds.Contains(viewerId)
                || chat.ParticipantIds.Count != 2 || chat.ParticipantIds[0] == chat.ParticipantIds[1]
                || chat.ParticipantIds.Contains(Guid.Empty))
            {
                continue;
            }

            foreach (var (reader, readAt) in PendingReads(chat, fromUtc, untilUtc))
            {
                if (--remaining < 0 || !await NotifyReadAsync(chat, reader, readAt, cancellationToken))
                {
                    return;
                }
            }

            var messages = PendingMessages(chat, fromUtc, untilUtc).Take(remaining).ToList();
            if (messages.Count == 0)
            {
                continue;
            }

            if (chat.OrganizationId != PersonalFriendScopeAttribute.PartitionId)
            {
                try
                {
                    roster ??= await directory.GetRosterAsync(cancellationToken);
                }
                catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
                {
                    logger.LogWarning(exception, "Could not verify chat participants for notification recovery");
                    return;
                }

                if (!chat.ParticipantIds.All(roster.MemberIds.Contains))
                {
                    continue;
                }
            }

            foreach (var message in messages)
            {
                if (--remaining < 0 || !await NotifyMessageAsync(chat, viewerId, message, cancellationToken))
                {
                    return;
                }
            }
        }
    }

    internal static IEnumerable<ChatMessage> PendingMessages(ChatConversation chat, DateTime fromUtc, DateTime untilUtc) =>
        chat.Messages.Where(message => message.NotificationPending && message.SentAt >= fromUtc
            && message.SentAt < untilUtc && chat.ParticipantIds.Contains(message.SenderId));

    internal static IEnumerable<(Guid Reader, DateTime ReadAt)> PendingReads(
        ChatConversation chat, DateTime fromUtc, DateTime untilUtc)
    {
        if (chat.PendingReadAt is null)
        {
            yield break;
        }

        foreach (var reader in chat.ParticipantIds)
        {
            if (chat.PendingReadAt.TryGetValue(reader.ToString(), out var readAt)
                && chat.LastReadAt.TryGetValue(reader.ToString(), out var watermark)
                && watermark >= readAt && readAt >= fromUtc && readAt < untilUtc)
            {
                yield return (reader, readAt);
            }
        }
    }

    public async Task<bool> NotifyMessageAsync(
        ChatConversation chat, Guid viewerId, ChatMessage message, CancellationToken cancellationToken)
    {
        if (chat.OrganizationId != storage.OrganizationId || chat.ParticipantIds.Count != 2
            || !chat.ParticipantIds.Contains(message.SenderId) || !chat.ParticipantIds.Contains(viewerId))
        {
            return false;
        }

        try
        {
            var recipient = chat.ParticipantIds.First(id => id != message.SenderId);
            if (!chat.LastReadAt.TryGetValue(recipient.ToString(), out var readAt) || readAt < message.SentAt)
            {
                var sender = await database.UserReplicas.Where(replica => replica.UserId == message.SenderId)
                    .Select(replica => replica.DisplayName)
                    .FirstOrDefaultAsync(cancellationToken);
                var preview = message.Content.Length > ChatConstants.NotificationPreviewLength
                    ? message.Content[..ChatConstants.NotificationPreviewLength] + ChatConstants.PreviewEllipsis
                    : message.Content;
                if (await conversations.IsUnreadNotificationPendingAsync(chat.Id, recipient, message, cancellationToken))
                {
                    await publisher.PublishChatMessageSentAsync(
                        new ChatMessageSentEvent(
                            recipient,
                            string.IsNullOrWhiteSpace(sender) ? ChatConstants.UnknownDisplayName : sender,
                            preview,
                            ParseConversationId(chat.Id),
                            chat.Id,
                            message.Id,
                            message.SentAt),
                        cancellationToken);
                }
            }

            await conversations.ConfirmMessageNotificationAsync(chat.Id, viewerId, message.Id, cancellationToken);
            return true;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Chat notification was not confirmed for message {MessageId}", message.Id);
            return false;
        }
    }

    public async Task<bool> NotifyReadAsync(
        ChatConversation chat, Guid readerId, DateTime readAt, CancellationToken cancellationToken)
    {
        if (chat.OrganizationId != storage.OrganizationId || !chat.ParticipantIds.Contains(readerId))
        {
            return false;
        }

        try
        {
            await publisher.PublishChatMessageReadAsync(
                new ChatMessageReadEvent(readerId, ParseConversationId(chat.Id), readAt, chat.Id), cancellationToken);
            await conversations.ConfirmReadNotificationAsync(chat.Id, readerId, readAt, cancellationToken);
            return true;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Read receipt was not confirmed for conversation {ChatId}", chat.Id);
            return false;
        }
    }

    private static Guid? ParseConversationId(string id) => Guid.TryParse(id, out var value) ? value : null;
}
