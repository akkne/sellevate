using Sellevate.Notification.Features.Notifications.Models;

namespace Sellevate.Notification.Features.Notifications.Services.Abstract;

/// <summary>
/// Phase 40.13. Every member takes the organization explicitly rather than reading an ambient
/// context: the store is a singleton, so it has no current organization, and the compiler refusing
/// to build a call without one is a stronger guarantee than a convention. The tenant is resolved
/// once, in <c>NotificationService</c>, which is scoped and therefore does have a context.
/// </summary>
public interface INotificationStore
{
    /// <summary>
    /// Apply and record the domain key atomically. False means the delivery is already complete.
    /// A replay may finish preparing an email interrupted before its first send attempt.
    /// </summary>
    Task<bool> PrependAsync(
        Guid organizationId,
        Guid recipientUserId,
        NotificationRecord notification,
        int inboxCapacity,
        TimeSpan retention,
        bool sendEmail = false,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<NotificationRecord>> GetAllAsync(
        Guid organizationId,
        Guid recipientUserId,
        CancellationToken cancellationToken = default);

    Task<bool> ReplaceAsync(
        Guid organizationId,
        Guid recipientUserId,
        NotificationRecord updatedNotification,
        TimeSpan retention,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid organizationId, Guid recipientUserId, Guid notificationId, CancellationToken cancellationToken = default);

    Task ReplaceAllAsync(
        Guid organizationId,
        Guid recipientUserId,
        IReadOnlyList<NotificationRecord> notifications,
        TimeSpan retention,
        CancellationToken cancellationToken = default);
}
