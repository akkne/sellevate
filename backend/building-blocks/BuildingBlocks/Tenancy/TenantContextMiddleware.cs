using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Sellevate.BuildingBlocks.Identity;

namespace Sellevate.BuildingBlocks.Tenancy;

/// <summary>
/// Derives the tenant and platform mode exclusively from the validated JWT. Run after
/// authentication and authorization so anonymous callers retain the normal 401 response.
/// </summary>
public sealed class TenantContextMiddleware(RequestDelegate next)
{

    /// <summary>
    /// Resolves the organization and platform-wide mode onto <paramref name="tenantContext"/>, then
    /// gates the request if the endpoint is marked <see cref="TenantScopedAttribute"/> and neither
    /// could be established.
    ///
    /// <para>
    /// Platform staff normally hold no membership and therefore no organization claim, so a
    /// tenant-scoped route must not turn them away: their scope is <em>every</em> organization,
    /// which is a wider answer to "which tenant is this?" rather than a missing one.
    /// </para>
    ///
    /// <para>
    /// A demo caller (<see cref="DemoCallers.IsDemoCaller"/>) is the third exception, and a
    /// narrower one: it passes the gate without entering platform-wide mode and without an
    /// organization, so <see cref="ITenantContext"/> stays in the same "neither" state
    /// <see cref="TenantConnectionInterceptor"/> already treats as fail-closed — global content
    /// only, nothing tenant-scoped, never another organization's data. Only a caller who is
    /// scoped to no organization, is not platform staff, and is not the demo caller gets 403.
    /// </para>
    /// </summary>
    public async Task InvokeAsync(HttpContext httpContext, TenantContext tenantContext)
    {
        var claim = httpContext.User.Identity?.IsAuthenticated == true
            ? IdentityHeaders.ResolveOrganizationId(httpContext.User)
            : null;
        var organizationIdWasResolved = Guid.TryParse(claim, out var organizationId)
            && organizationId != Guid.Empty;

        if (organizationIdWasResolved)
        {
            tenantContext.SetOrganization(organizationId);
        }

        var callerIsPlatformStaff = IsPlatformStaff(httpContext.User);
        if (callerIsPlatformStaff)
        {
            tenantContext.EnterPlatformMode();
        }

        var callerIsDemo = DemoCallers.IsDemoCaller(httpContext.User);

        var routeRequiresTenantScope = httpContext.GetEndpoint()?.Metadata.GetMetadata<TenantScopedAttribute>() is not null;
        if (routeRequiresTenantScope && !organizationIdWasResolved && !callerIsPlatformStaff && !callerIsDemo)
        {
            httpContext.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        await next(httpContext);
    }

    /// <summary>
    /// Reads the role off the validated principal only, through <see cref="Tenancy.PlatformRoles"/> so
    /// the two role names live in exactly one place. An impersonation token is minted with
    /// <c>role: User</c> on purpose (Phase 40.9), so impersonating never confers platform-wide
    /// reads — the impersonator sees exactly the one organization they borrowed.
    /// </summary>
    private static bool IsPlatformStaff(ClaimsPrincipal? principal)
        => Tenancy.PlatformRoles.IsPlatformStaff(principal);
}
