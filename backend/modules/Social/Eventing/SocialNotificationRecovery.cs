using Microsoft.EntityFrameworkCore;
using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Social.Features.Chat.Services.Implementation;
using Sellevate.Social.Features.Discuss.Services.Implementation;
using Sellevate.Social.Features.Friends.Models;
using Sellevate.Social.Infrastructure.Data;
using Sellevate.Social.Infrastructure.Identity;

namespace Sellevate.Social.Eventing;

/// <summary>
/// Only system jobs may scan across tenants. Each notification is addressed using the persisted
/// organization and an active participant. A personal friendship addresses the participant's
/// own inbox. The scan never reads another module's database.
/// </summary>
internal sealed class SocialNotificationRecovery(
    SocialDbContext database,
    ITenantContext tenant,
    IIdentityNotifications contacts,
    IEventPublisher events,
    IServiceScopeFactory scopes,
    ChatConversationRepository chats,
    ILogger<SocialNotificationRecovery> logger)
{
    private const int PageSize = 100;

    internal static DateTime ReplayFromUtc(DateTime activatedUtc, DateTime untilUtc)
    {
        var yesterday = untilUtc.AddDays(-1);
        return yesterday < activatedUtc ? activatedUtc : yesterday;
    }

    public async Task<bool> RecoverSqlAsync(DateTime fromUtc, DateTime untilUtc, CancellationToken token)
    {
        RequireSystem();
        var delivered = true;
        var recent = database.Friendships.IgnoreQueryFilters().AsNoTracking()
            .Where(row => (row.Status == FriendshipStatus.Pending && row.CreatedAt >= fromUtc && row.CreatedAt < untilUtc)
                || (row.Status == FriendshipStatus.Accepted && row.AcceptedAt >= fromUtc && row.AcceptedAt < untilUtc));
        Guid? after = null;
        while (true)
        {
            var query = after is { } cursor ? recent.Where(row => row.Id.CompareTo(cursor) > 0) : recent;
            var page = await query.OrderBy(row => row.Id).Take(PageSize).ToListAsync(token);
            foreach (var friendship in page)
            {
                delivered &= await RecoverFriendshipAsync(friendship, token);
            }

            if (page.Count < PageSize)
            {
                break;
            }

            after = page[^1].Id;
        }

        delivered &= await RecoverRepliesAsync(fromUtc, untilUtc, token);
        return delivered;
    }

    /// <summary>
    /// A request can be declined, cancelled, accepted, or revived under the same ID while a page
    /// is being processed. Recheck the transition immediately before publication.
    /// </summary>
    private async Task<bool> RecoverFriendshipAsync(Friendship friendship, CancellationToken token)
    {
        var organization = friendship.OrganizationId;
        var pending = friendship.Status == FriendshipStatus.Pending;
        var actor = pending ? friendship.RequesterId : friendship.AddresseeId;
        var recipient = pending ? friendship.AddresseeId : friendship.RequesterId;
        var name = await ActiveSenderAsync(organization, actor, recipient, token);
        if (name is null)
        {
            return true;
        }

        var current = await database.Friendships.IgnoreQueryFilters().AnyAsync(row =>
            row.OrganizationId == organization && row.Id == friendship.Id && row.Status == friendship.Status
            && row.RequesterId == friendship.RequesterId && row.AddresseeId == friendship.AddresseeId
            && row.CreatedAt == friendship.CreatedAt && row.AcceptedAt == friendship.AcceptedAt, token);
        if (!current)
        {
            return true;
        }

        var inbox = SocialEventPublisher.Inbox(organization, recipient);
        if (pending)
        {
            var request = new FriendRequestReceivedEvent(recipient, name, actor, friendship.Id, friendship.CreatedAt);
            return await TryPublishAsync(Topics.FriendRequestReceived, inbox, request, token);
        }

        var accepted = new FriendRequestAcceptedEvent(recipient, name, actor, friendship.Id, friendship.AcceptedAt);
        return await TryPublishAsync(Topics.FriendRequestAccepted, inbox, accepted, token);
    }

    private async Task<bool> RecoverRepliesAsync(DateTime fromUtc, DateTime untilUtc, CancellationToken token)
    {
        var delivered = true;
        var replies = database.DiscussReplies.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.CreatedAt >= fromUtc && row.CreatedAt < untilUtc
                && row.OrganizationId == row.Thread.OrganizationId && row.AuthorId != row.Thread.AuthorId
                && row.OrganizationId != PersonalFriendScopeAttribute.PartitionId);
        Guid? after = null;
        while (true)
        {
            var query = after is { } cursor ? replies.Where(row => row.Id.CompareTo(cursor) > 0) : replies;
            var page = await query.OrderBy(row => row.Id).Take(PageSize)
                .Select(row => new { row.Id, row.OrganizationId, row.AuthorId, row.ThreadId, Recipient = row.Thread.AuthorId })
                .ToListAsync(token);
            foreach (var reply in page)
            {
                var name = await ActiveSenderAsync(reply.OrganizationId, reply.AuthorId, reply.Recipient, token);
                if (name is null)
                {
                    continue;
                }

                var content = await replies.Where(row =>
                    row.Id == reply.Id && row.OrganizationId == reply.OrganizationId && row.AuthorId == reply.AuthorId
                    && row.ThreadId == reply.ThreadId && row.Thread.AuthorId == reply.Recipient)
                    .Select(row => new { row.Body, row.Thread.Title }).SingleOrDefaultAsync(token);
                if (content is not null)
                {
                    var payload = new DiscussReplyCreatedEvent(reply.Recipient, reply.AuthorId, name,
                        reply.ThreadId, content.Title, reply.Id, DiscussService.Preview(content.Body));
                    delivered &= await TryPublishAsync(Topics.DiscussReplyCreated, reply.OrganizationId, payload, token);
                }
            }

            if (page.Count < PageSize)
            {
                return delivered;
            }

            after = page[^1].Id;
        }
    }

    /// <summary>
    /// A failed recipient must not block other recoverable facts. Keep the previous cursor so
    /// the failed window can be retried using the same domain keys.
    /// </summary>
    private async Task<bool> TryPublishAsync<T>(
        string eventType, Guid inbox, T payload, CancellationToken token)
    {
        try
        {
            await events.PublishAsync(eventType, payload, organizationId: inbox, cancellationToken: token);
            return true;
        }
        catch (Exception exception) when (!token.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Social notification reconciliation will retry {EventType}", eventType);
            return false;
        }
    }

    public async Task RecoverChatsAsync(DateTime fromUtc, DateTime untilUtc, CancellationToken token)
    {
        RequireSystem();
        string? after = null;
        while (true)
        {
            var page = await chats.FindPendingAsync(fromUtc, untilUtc, after, PageSize, token);
            foreach (var key in page)
            {
                if (key.OrganizationId == Guid.Empty || key.Participants.Count != 2 || key.Participants.Contains(Guid.Empty)
                    || key.Participants[0] == key.Participants[1])
                {
                    continue;
                }

                await using var scope = scopes.CreateAsyncScope();
                var services = scope.ServiceProvider;
                services.GetRequiredService<TenantContext>().SetOrganization(key.OrganizationId);
                var repository = services.GetRequiredService<ChatConversationRepository>();
                var chat = await repository.FindForParticipantAsync(key.Id, key.Participants[0], token);
                if (chat is null || chat.OrganizationId != key.OrganizationId || !chat.ParticipantIds.SequenceEqual(key.Participants))
                {
                    continue;
                }

                var delivery = services.GetRequiredService<ChatNotificationDelivery>();
                foreach (var (reader, readAt) in ChatNotificationDelivery.PendingReads(chat, fromUtc, untilUtc))
                {
                    await delivery.NotifyReadAsync(chat, reader, readAt, token);
                }

                var messages = ChatNotificationDelivery.PendingMessages(chat, fromUtc, untilUtc).Take(PageSize).ToList();
                if (messages.Count > 0 &&
                    await ActiveSenderAsync(key.OrganizationId, key.Participants[0], key.Participants[1], token) is not null)
                {
                    foreach (var message in messages)
                    {
                        if (!await delivery.NotifyMessageAsync(chat, message.SenderId, message, token))
                        {
                            break;
                        }
                    }
                }
            }

            if (page.Count < PageSize)
            {
                return;
            }

            after = page[^1].Id;
        }
    }

    private async Task<string?> ActiveSenderAsync(Guid organization, Guid actor, Guid recipient, CancellationToken token)
    {
        if (organization == Guid.Empty || actor == Guid.Empty || recipient == Guid.Empty || actor == recipient)
        {
            return null;
        }

        var receiver = await contacts.FindAsync(recipient, SocialEventPublisher.Inbox(organization, recipient), token);
        if (receiver?.UserId != recipient)
        {
            return null;
        }

        var sender = await contacts.FindAsync(actor, SocialEventPublisher.Inbox(organization, actor), token);
        return sender?.UserId == actor ? sender.DisplayName : null;
    }

    private void RequireSystem()
    {
        if (!tenant.IsSystem)
        {
            throw new UnauthorizedAccessException("Notification recovery requires a system scope.");
        }
    }
}
