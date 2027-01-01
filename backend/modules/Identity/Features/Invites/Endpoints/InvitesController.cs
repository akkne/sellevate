using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Identity.Common.Constants;
using Sellevate.Identity.Features.Invites.Models;
using Sellevate.Identity.Features.Invites.Services.Abstract;

namespace Sellevate.Identity.Features.Invites.Endpoints;

/// <summary>
/// Team leaders can read their roster. The platform superadministrator alone can change it.
/// Platform-wide access passes the tenant middleware, but these actions always require the
/// specific organization selected in the signed token.
/// </summary>
[ApiController]
[Route("invites")]
[Authorize(Policy = AuthorizationPolicies.RequireOrganizationAdministrator)]
[TenantScoped]
public sealed class InvitesController(IInviteService inviteService, ITenantContext tenantContext) : ControllerBase
{
    /// <summary>
    /// The organization's invites, newest first. Defaults to the pending ones — an accepted invite
    /// is a membership now and belongs on the roster instead.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<InviteSummaryDto>>> ListInvites(
        [FromQuery] InviteStatusFilter status = InviteStatusFilter.Pending,
        CancellationToken cancellationToken = default)
        => tenantContext.OrganizationId is null
            ? Forbid()
            : Ok(await inviteService.ListAsync(status, cancellationToken));

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.RequireSuperAdministrator)]
    public async Task<ActionResult<CreateInvitesResponseDto>> CreateInvites(
        [FromBody] CreateInvitesRequestDto request,
        CancellationToken cancellationToken)
    {
        if (tenantContext.OrganizationId is null)
        {
            return Forbid();
        }

        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var invitedByUserId))
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await inviteService.CreateAsync(request, invitedByUserId, cancellationToken));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
    }

    [HttpDelete("{inviteId:guid}")]
    [Authorize(Policy = AuthorizationPolicies.RequireSuperAdministrator)]
    public async Task<IActionResult> RevokeInvite(Guid inviteId, CancellationToken cancellationToken)
    {
        if (tenantContext.OrganizationId is null)
        {
            return Forbid();
        }

        var wasRevoked = await inviteService.RevokeAsync(inviteId, cancellationToken);
        return wasRevoked ? NoContent() : NotFound();
    }
}
