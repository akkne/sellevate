namespace Sellevate.BuildingBlocks.Identity;

/// <summary>
/// A module-local read model of Identity display fields. SQL projections update within
/// the transaction that changes the user. Other modules never write to Identity's tables.
/// </summary>
public class UserReplica
{
    /// <summary>The user's id, as issued by Identity. Primary key in every replica table.</summary>
    public Guid UserId { get; set; }

    /// <summary>Display name, refreshed from <c>user.registered</c> / <c>user.updated</c>.</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Avatar storage key, refreshed from <c>user.avatar.changed</c>; null if none.</summary>
    public string? AvatarKey { get; set; }

    /// <summary>When this replica row was last updated from an event (UTC).</summary>
    public DateTimeOffset UpdatedAt { get; set; }
}
