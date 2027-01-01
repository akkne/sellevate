namespace Sellevate.BuildingBlocks.Contracts.Identity;

/// <summary>Reads the active roster of the current organization and validates friend visibility.</summary>
public interface IIdentityDirectory
{
    Task<IdentityRoster> GetRosterAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Use the authenticated user's ID and the selected tenant context. The caller must verify
    /// that a pending friend request exists before setting <paramref name="existingRequest"/>.
    /// </summary>
    Task<IReadOnlyList<IdentityPerson>> FindFriendsAsync(
        Guid callerId,
        string? query,
        Guid? targetId,
        CancellationToken cancellationToken = default,
        bool personal = false,
        bool existingRequest = false);
}

public sealed record IdentityRoster(IReadOnlyList<Guid> MemberIds, IReadOnlyList<Guid> AdministratorIds);

public sealed record IdentityPerson(Guid UserId, string DisplayName, string? Nickname);
