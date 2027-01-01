namespace Sellevate.Notification.Features.Notifications.Emails.Delayed;

public interface IDelayedChatEmailScheduler
{
    /// <summary>Disabled mail records a final skipped receipt instead of retaining a backlog.</summary>
    Task ScheduleAsync(PendingChatEmail pending, bool emailConfigured, CancellationToken cancellationToken = default);

    /// <summary>Only move forward, even if an older receipt is replayed after a restart.</summary>
    Task MarkConversationReadAsync(
        Guid organizationId,
        Guid readerUserId,
        Guid? conversationId,
        DateTime readAt,
        string? chatId = null,
        CancellationToken cancellationToken = default);

    /// <summary>Read without popping a batch. Each message is claimed immediately before its attempt.</summary>
    Task<IReadOnlyList<PendingChatEmail>> GetDueAsync(
        DateTime asOf, int maximumItems, CancellationToken cancellationToken = default);

    /// <summary>Atomically recheck read state and reserve this exact message for a single sending attempt.</summary>
    Task<bool> TryBeginAsync(PendingChatEmail pending, bool eligible, CancellationToken cancellationToken);
}
