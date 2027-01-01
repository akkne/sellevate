using System.Security.Claims;

namespace Sellevate.BuildingBlocks.Tenancy;

/// <summary>
/// Platform staff roles from the validated JWT <c>role</c> claim.
/// <see cref="AuthorizationPolicies"/> and <see cref="TenantContextMiddleware"/> use
/// the same values to authorize staff and set platform-wide visibility for EF and
/// PostgreSQL RLS. Organization roles such as <c>TenancyAdmin</c> and
/// <c>TenancySuperAdmin</c> come from <c>org_role</c> and never grant platform access.
/// </summary>
public static class PlatformRoles
{
    /// <summary>Value of the JWT `role` claim for a platform administrator.</summary>
    public const string Administrator = "Admin";

    /// <summary>Value of the JWT `role` claim for a platform superadministrator.</summary>
    public const string SuperAdministrator = "SuperAdmin";

    /// <summary>
    /// Both platform roles. Order is not significant; membership is.
    /// </summary>
    public static readonly IReadOnlyList<string> All = [Administrator, SuperAdministrator];

    /// <summary>
    /// <see langword="true"/> when <paramref name="principal"/> holds either platform role.
    ///
    /// <para>
    /// Returns <see langword="false"/> for an unauthenticated principal, so a request that never
    /// carried a token cannot reach platform-wide mode. Callers deciding what a platform
    /// administrator may <i>do</i> should use an authorization policy instead; this answers only
    /// what they may <i>see across organizations</i>.
    /// </para>
    /// </summary>
    public static bool IsPlatformStaff(ClaimsPrincipal? principal)
    {
        if (principal?.Identity?.IsAuthenticated != true)
        {
            return false;
        }

        return All.Any(principal.IsInRole);
    }
}
