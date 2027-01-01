using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Learning.Features.Content.Models;

/// <summary>
/// Learning renders lessons and exercises from this tenant-specific profile projection.
/// <c>OrganizationProfileHandler</c> updates it in the same SQL transaction as the
/// original Organization profile and AI's projection. Both modules parse the JSON
/// collections with <c>OrganizationProfileSnapshot.FromJson</c>.
/// </summary>
public sealed class OrganizationProfileReplica : ITenantScoped
{
    public Guid OrganizationId { get; set; }

    public string? Product { get; set; }

    public string? Icp { get; set; }

    public string? Tone { get; set; }

    public string ObjectionsJson { get; set; } = "[]";

    public string ScriptJson { get; set; } = "[]";

    public string GlossaryJson { get; set; } = "{}";

    public string BannedClaimsJson { get; set; } = "[]";

    /// <summary>
    /// Source timestamp used by the local handler to reject older revisions.
    /// </summary>
    public DateTime UpdatedAt { get; set; }
}
