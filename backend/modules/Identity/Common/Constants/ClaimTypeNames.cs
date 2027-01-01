using Sellevate.BuildingBlocks.Tenancy;
namespace Sellevate.Identity.Common.Constants;

/// <summary>
/// JWT claims shared by the API and frontend. See <see cref="AuthorizationPolicies.OrganizationRoleClaimType"/>
/// for the organization role claim.
/// </summary>
public static class ClaimTypeNames
{
    /// <summary>
    /// Raw JWT subject, used when the token handler has not mapped it to ClaimTypes.NameIdentifier.
    /// </summary>
    public const string Subject = "sub";

    /// <summary>The user's display name, carried so the frontend can render a session without a
    /// profile round-trip.</summary>
    public const string DisplayName = "displayName";

    /// <summary>
    /// The organization the token is scoped to. Absent when the holder has no active membership —
    /// absence means "no organization", never "every organization".
    /// </summary>
    public const string OrganizationId = "org_id";
}
