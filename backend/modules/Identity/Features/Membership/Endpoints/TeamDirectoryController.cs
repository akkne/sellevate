using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sellevate.BuildingBlocks.Identity;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Identity.Features.Membership.Models;

namespace Sellevate.Identity.Features.Membership.Endpoints;

[ApiController]
[Authorize]
[TenantScoped]
[Route("memberships/team")]
public sealed class TeamDirectoryController(TeamDirectory directory) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TeamMemberDto>>> GetTeam(CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(IdentityHeaders.ResolveUserId(User), out var viewerId))
        {
            return Unauthorized();
        }

        var members = await directory.ReadAsync(viewerId, cancellationToken);
        return members is null ? Forbid() : Ok(members);
    }
}
