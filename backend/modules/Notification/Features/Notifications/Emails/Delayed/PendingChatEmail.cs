namespace Sellevate.Notification.Features.Notifications.Emails.Delayed;

/// <summary>One message in the existing Redis unread-chat schedule.</summary>
public sealed record PendingChatEmail(
    Guid OrganizationId,
    Guid RecipientUserId,
    string Body,
    string? ActionUrl,
    Guid? ConversationId,
    DateTime MessageSentAt,
    DateTime DueAt,
    string? ChatId = null,
    string? DeliveryKey = null)
{
    internal string? StoredMember { get; init; }
    internal bool UsesLegacyWatermark { get; init; }
}
