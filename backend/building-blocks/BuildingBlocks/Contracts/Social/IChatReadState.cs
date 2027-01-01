namespace Sellevate.BuildingBlocks.Contracts.Social;

/// <summary>Checks an unread-chat reminder against the recipient's current inbox scope.</summary>
public interface IChatReadState
{
    /// <summary>
    /// True only for an incoming message still present and unread at the given UTC instant.
    /// A failed lookup throws so the notification job can retry without claiming the email.
    /// </summary>
    Task<bool> IsUnreadAsync(Guid recipientUserId, string chatId, DateTime sentAt, CancellationToken cancellationToken);
}
