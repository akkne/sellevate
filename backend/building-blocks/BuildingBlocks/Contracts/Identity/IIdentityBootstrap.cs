namespace Sellevate.BuildingBlocks.Contracts.Identity;

/// <summary>Issues or recovers the pending administrator invitation for a provisioned organization.</summary>
public interface IIdentityBootstrap
{
    /// <summary>Check that the current actor is still a platform SuperAdmin before creating an organization.</summary>
    Task EnsureAuthorizedAsync(Guid actorUserId, CancellationToken cancellationToken = default);

    /// <exception cref="UnauthorizedAccessException">The actor is not a platform SuperAdmin or the organization is suspended.</exception>
    /// <exception cref="ArgumentException">The organization or invitation data is invalid.</exception>
    Task<IdentityBootstrapInvite> BootstrapAdministratorAsync(
        Guid organizationId,
        string organizationName,
        string organizationSlug,
        string email,
        string? role,
        Guid actorUserId,
        CancellationToken cancellationToken = default);
}

public sealed record IdentityBootstrapInvite(Guid InviteId, string Email, DateTime ExpiresAt);
