namespace Sellevate.Notification.Features.Notifications.Models;

/// <summary>
/// RelatedEntityId is the existing client-facing reference. DeliveryKey can identify
/// an individual transition or a chat message without changing that reference.
/// </summary>
public sealed record CreateNotificationRequest(
    Guid RecipientUserId,
    NotificationType NotificationType,
    string Title,
    string Body,
    string? ActionUrl,
    string? RelatedEntityId,
    bool SendEmail = false,
    string? InboxSubject = null,
    string? DeliveryKey = null,
    DateTime? SentAt = null);
