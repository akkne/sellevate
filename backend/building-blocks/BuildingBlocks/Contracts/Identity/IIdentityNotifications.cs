namespace Sellevate.BuildingBlocks.Contracts.Identity;

/// <summary>System-only address lookup for notification delivery and recent registration recovery.</summary>
public interface IIdentityNotifications
{
    /// <summary>A personal inbox uses the recipient's own id. A team requires an active membership.</summary>
    Task<NotificationContact?> FindAsync(
        Guid userId, Guid organizationId, CancellationToken cancellationToken = default);

    /// <summary>Read [fromUtc, untilUtc) in stable user-id order, with at most 500 entries per page.</summary>
    Task<IReadOnlyList<NotificationContact>> RegisteredAsync(
        DateTime fromUtc, DateTime untilUtc, Guid? after, int take,
        CancellationToken cancellationToken = default);
}

public sealed record NotificationContact(Guid UserId, string Email, string DisplayName);
