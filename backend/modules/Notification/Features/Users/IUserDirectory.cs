namespace Sellevate.Notification.Features.Users;

/// <summary>
/// The existing Redis projection of identity events. Email delivery checks current access
/// and contact details through the Identity module.
/// </summary>
public interface IUserDirectory
{
    Task<UserProfile?> GetAsync(Guid userId, CancellationToken cancellationToken = default);

    Task UpsertAsync(UserProfile profile, CancellationToken cancellationToken = default);

    /// <summary>Updates only the display name, leaving the stored email untouched. No-op if the
    /// user is not yet replicated.</summary>
    Task UpdateDisplayNameAsync(Guid userId, string displayName, CancellationToken cancellationToken = default);

    Task RemoveAsync(Guid userId, CancellationToken cancellationToken = default);
}
