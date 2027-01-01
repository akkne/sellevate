namespace Sellevate.Ai.Identity;

/// <summary>
/// AI's user projection updates in Identity's SQL transaction. A single platform
/// account can hold several memberships, so this row is keyed by user ID.
/// Dialog access still depends on the session's organization and caller.
/// </summary>
public sealed class UserReplica
{
    public Guid UserId { get; set; }
    public string Email { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string? AvatarKey { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
