using Microsoft.AspNetCore.Authorization;
using Sellevate.BuildingBlocks.Identity;
using Sellevate.Organization.Features.Organizations.Exceptions;
using Sellevate.Organization.Features.Organizations.Services.Abstract;

namespace Sellevate.Organization.Infrastructure;

internal sealed class OrganizationAccess(IHttpContextAccessor http, IAuthorizationService authorization) : IOrganizationAccess
{
    public async Task RequireAsync(string policy, Guid? actorUserId = null, Guid? organizationId = null)
    {
        var principal = http.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated != true
            || (actorUserId is { } actor
                && (actor == Guid.Empty || !Guid.TryParse(IdentityHeaders.ResolveUserId(principal), out var subject) || subject != actor))
            || (organizationId is { } tenant
                && (!Guid.TryParse(IdentityHeaders.ResolveOrganizationId(principal), out var id) || tenant != id))
            || !(await authorization.AuthorizeAsync(principal, policy)).Succeeded)
        {
            throw new OrganizationAccessDeniedException();
        }
    }
}
