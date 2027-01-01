using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace Sellevate.BuildingBlocks.Tenancy;

/// <summary>
/// Platform roles grant platform access. Organization roles grant access only within the
/// organization from the same signed token. Impersonation uses the effective subject's role.
/// </summary>
public static class AuthorizationPolicies
{
    /// <summary>Platform `Admin` or `SuperAdmin`. The gate for platform content administration.</summary>
    public const string RequirePlatformAdministrator = "RequirePlatformAdmin";

    /// <summary>Platform `SuperAdmin` only. Reserved for adding/removing users at platform level
    /// and for impersonation.</summary>
    public const string RequireSuperAdministrator = "RequireSuperAdmin";

    /// <summary>An organization's own administrator, or any platform administrator.</summary>
    public const string RequireOrganizationAdministrator = "RequireOrgAdmin";

    /// <summary>An organization's own superadmin, or a platform `SuperAdmin`. Gates adding and
    /// removing the organization's users — and nothing else.</summary>
    public const string RequireOrganizationSuperAdministrator = "RequireOrgSuperAdmin";

    /// <summary>Value of the JWT `role` claim for a platform administrator. Aliases
    /// <see cref="PlatformRoles.Administrator"/> so the modules and the tenancy middleware
    /// cannot drift apart on the string that decides who reads across every organization.</summary>
    public const string AdministratorRole = PlatformRoles.Administrator;

    /// <summary>Value of the JWT `role` claim for a platform superadministrator. Aliases
    /// <see cref="PlatformRoles.SuperAdministrator"/>.</summary>
    public const string SuperAdministratorRole = PlatformRoles.SuperAdministrator;

    /// <summary>Value of the JWT `org_role` claim for an organization's administrator.</summary>
    public const string TenancyAdministratorOrganizationRole = "TenancyAdmin";

    /// <summary>Value of the JWT `org_role` claim for an organization's superadministrator.</summary>
    public const string TenancySuperAdministratorOrganizationRole = "TenancySuperAdmin";

    /// <summary>The JWT claim carrying the organization-scoped role, minted by Identity.</summary>
    public const string OrganizationRoleClaimType = "org_role";

    /// <summary>
    /// Registers all four policies. Call as `services.AddAuthorization(AuthorizationPolicies.Register)`
    /// so no module can drift into its own interpretation of a policy name.
    /// </summary>
    public static void Register(AuthorizationOptions authorizationOptions)
    {
        authorizationOptions.AddPolicy(RequirePlatformAdministrator, policy =>
            policy.RequireAuthenticatedUser().RequireAssertion(authorizationContext =>
                IsPlatformAdministrator(authorizationContext.User)));

        authorizationOptions.AddPolicy(RequireSuperAdministrator, policy =>
            policy.RequireAuthenticatedUser().RequireRole(SuperAdministratorRole));

        authorizationOptions.AddPolicy(RequireOrganizationAdministrator, policy =>
            policy.RequireAuthenticatedUser().RequireAssertion(authorizationContext =>
                IsPlatformAdministrator(authorizationContext.User)
                || HasOrganizationRole(authorizationContext.User, TenancyAdministratorOrganizationRole)
                || HasOrganizationRole(authorizationContext.User, TenancySuperAdministratorOrganizationRole)));

        authorizationOptions.AddPolicy(RequireOrganizationSuperAdministrator, policy =>
            policy.RequireAuthenticatedUser().RequireAssertion(authorizationContext =>
                authorizationContext.User.IsInRole(SuperAdministratorRole)
                || HasOrganizationRole(
                    authorizationContext.User, TenancySuperAdministratorOrganizationRole)));
    }

    private static bool IsPlatformAdministrator(ClaimsPrincipal authenticatedPrincipal)
        => authenticatedPrincipal.IsInRole(AdministratorRole)
           || authenticatedPrincipal.IsInRole(SuperAdministratorRole);

    private static bool HasOrganizationRole(
        ClaimsPrincipal authenticatedPrincipal, string organizationRole)
        => authenticatedPrincipal.HasClaim(claim =>
            claim.Type == OrganizationRoleClaimType && claim.Value == organizationRole);
}
