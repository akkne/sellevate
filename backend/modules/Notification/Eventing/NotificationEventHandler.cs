using Microsoft.Extensions.Options;
using Sellevate.BuildingBlocks.Email.Abstract;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.Notification.Features.Notifications.Emails.Delayed;
using Sellevate.Notification.Features.Notifications.Services.Abstract;
using Sellevate.Notification.Infrastructure.Configuration;

namespace Sellevate.Notification.Eventing;

/// <summary>Writes the recipient's inbox and unread-chat schedule only after SQL commits.</summary>
internal sealed class NotificationEventHandler(
    INotificationEventMapper eventMapper,
    IDelayedChatEmailScheduler delayedChatEmailScheduler,
    IOptions<NotificationEmailConfiguration> emailConfiguration,
    ILogger<NotificationEventHandler> logger) : LocalEventHandler(logger)
{
    protected override bool AfterCommit => true;

    protected override IReadOnlyCollection<string> Topics =>
    [
        BuildingBlocks.Eventing.Topics.AchievementUnlocked,
        BuildingBlocks.Eventing.Topics.StreakMilestone,
        BuildingBlocks.Eventing.Topics.FriendRequestReceived,
        BuildingBlocks.Eventing.Topics.FriendRequestAccepted,
        BuildingBlocks.Eventing.Topics.ChatMessageSent,
        BuildingBlocks.Eventing.Topics.ChatMessageRead,
        BuildingBlocks.Eventing.Topics.DiscussReplyCreated,
        BuildingBlocks.Eventing.Topics.CompanyFollowUpDue,
        BuildingBlocks.Eventing.Topics.AssignmentIssued,
        BuildingBlocks.Eventing.Topics.AssignmentDeadlineApproaching,
        BuildingBlocks.Eventing.Topics.AssignmentReminder,
        BuildingBlocks.Eventing.Topics.AssignmentDeadlineDigest,
        BuildingBlocks.Eventing.Topics.DialogReviewCommented,
        BuildingBlocks.Eventing.Topics.DialogReviewResolved,
        BuildingBlocks.Eventing.Topics.DialogReviewDisputed,
    ];

    protected override async Task HandleAsync(
        EventEnvelope envelope,
        IServiceProvider scopedServices,
        CancellationToken cancellationToken)
    {
        if (envelope.Type == BuildingBlocks.Eventing.Topics.ChatMessageRead)
        {
            await HandleChatMessageReadAsync(envelope, cancellationToken);
            return;
        }

        var createRequest = eventMapper.Map(envelope);
        if (createRequest is null)
        {
            Logger.LogWarning(
                "Skipping unmappable event {EventId} of type {Type}",
                envelope.EventId, envelope.Type);
            return;
        }

        var notificationService = scopedServices.GetRequiredService<INotificationService>();
        await notificationService.CreateAsync(createRequest, cancellationToken);

        if (envelope.Type == BuildingBlocks.Eventing.Topics.ChatMessageSent)
        {
            await ScheduleUnreadChatEmailAsync(envelope, createRequest,
                scopedServices.GetRequiredService<IEmailSender>().IsConfigured, cancellationToken);
        }
    }

    /// <summary>
    /// Records the read watermark that suppresses a still-pending unread-chat email. The organization
    /// comes from the envelope rather than from ambient state — a handler's tenant is a property of
    /// the message in its hand — and cannot be empty here because the base class has already rejected
    /// an envelope without one.
    /// </summary>
    private async Task HandleChatMessageReadAsync(EventEnvelope envelope, CancellationToken cancellationToken)
    {
        var payload = envelope.DataAs<ChatMessageReadEvent>();
        if (payload is null || payload.ReaderUserId == Guid.Empty)
        {
            return;
        }

        await delayedChatEmailScheduler.MarkConversationReadAsync(
            envelope.OrganizationId!.Value,
            payload.ReaderUserId,
            payload.ConversationId,
            payload.ReadAt,
            payload.ChatId,
            cancellationToken);
    }

    /// <summary>
    /// Keep the exact UTC message time through replay. The Social reader uses it to find the
    /// original MongoDB message, and the grace period runs from the same instant.
    /// </summary>
    private async Task ScheduleUnreadChatEmailAsync(
        EventEnvelope envelope,
        Features.Notifications.Models.CreateNotificationRequest createRequest,
        bool emailConfigured,
        CancellationToken cancellationToken)
    {
        var messageSentAt = createRequest.SentAt ?? envelope.OccurredAt.UtcDateTime;
        var dueAt = messageSentAt.AddMinutes(Math.Max(0, emailConfiguration.Value.ChatUnreadDelayMinutes));
        var conversationId = Guid.TryParse(createRequest.RelatedEntityId, out var parsed) ? parsed : (Guid?)null;

        await delayedChatEmailScheduler.ScheduleAsync(
            new PendingChatEmail(
                envelope.OrganizationId!.Value,
                createRequest.RecipientUserId,
                createRequest.Body,
                createRequest.ActionUrl,
                conversationId,
                messageSentAt,
                dueAt,
                createRequest.RelatedEntityId,
                createRequest.DeliveryKey),
            emailConfigured,
            cancellationToken);
    }
}
