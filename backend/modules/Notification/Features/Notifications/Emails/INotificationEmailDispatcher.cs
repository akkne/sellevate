using Sellevate.Notification.Features.Notifications.Emails.Delayed;
using Sellevate.Notification.Features.Notifications.Models;

namespace Sellevate.Notification.Features.Notifications.Emails;

/// <summary>Delivery uses the stable business key recorded alongside the inbox or unread chat.</summary>
public sealed record NotificationEmailRequest(
    Guid Recipient,
    NotificationType Type,
    string Title,
    string Body,
    string? ActionUrl,
    string DeliveryKey,
    PendingChatEmail? Chat = null);

public interface INotificationEmailDispatcher
{
    Task DispatchAsync(NotificationEmailRequest request, CancellationToken cancellationToken = default);
}
