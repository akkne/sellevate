namespace Sellevate.Identity.Features.Organizations.Models;

/// <summary>
/// Organization status used during sign-in, before a tenant scope exists.
/// The local organization handler updates this cross-tenant projection within the registry transaction.
/// </summary>
public sealed class OrganizationReplica
{
    /// <summary>Primary key — the registry id minted by the Organization module.</summary>
    public Guid OrganizationId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Slug { get; set; } = string.Empty;

    public OrganizationReplicaStatus Status { get; set; } = OrganizationReplicaStatus.Active;

    public DateTime UpdatedAt { get; set; }
}
