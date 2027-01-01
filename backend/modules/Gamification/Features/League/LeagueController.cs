using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Gamification.Common.Constants;
using Sellevate.Gamification.Common.Extensions;
using Sellevate.Gamification.Features.League.Models;
using Sellevate.Gamification.Features.League.Services.Abstract;

namespace Sellevate.Gamification.Features.League;

/// <summary>
/// The host resolves <see cref="TenantScopedAttribute"/> against claims from the validated JWT.
/// </summary>
[ApiController]
[Route(RouteConstants.League)]
[Authorize]
[TenantScoped]
public sealed class LeagueController(ILeagueService leagueService, ITenantContext tenantContext) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<CurrentLeagueResponseDto>> GetCurrentLeague(CancellationToken cancellationToken = default)
    {
        if (!User.TryResolveUserId(out var userId))
        {
            return Unauthorized();
        }

        if (tenantContext.OrganizationId is null)
        {
            return Forbid();
        }

        var currentLeague = await leagueService.GetCurrentLeagueForUserAsync(userId, cancellationToken);
        return Ok(currentLeague);
    }
}
