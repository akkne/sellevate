using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Ai.Features.Organizations;

/// <summary>
/// AI resolves prompt placeholders from this profile projection in the <c>ai</c> schema.
/// <c>OrganizationProfileHandler</c> updates it in the same PostgreSQL transaction as
/// the original profile and Learning's projection. The organization ID is the primary
/// key. Compliance rules always belong to one organization.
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

    /// <summary>The source row's own <c>UpdatedAt</c>, not the time this replica was written.</summary>
    public DateTime UpdatedAt { get; set; }
}
