using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using Sellevate.Ai.Features.Dialog.Models;
using Sellevate.Ai.Features.Dialog.Services.Abstract;
using Sellevate.Ai.Features.Voice.Models;
using Sellevate.Ai.Features.Voice.Services.Abstract;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Ai.Features.Voice;

/// <summary>Opens, maintains and releases a metered connection for the authenticated learner.</summary>
[ApiController]
[Authorize]
[TenantScoped]
[Route("dialog/sessions/{sessionId}/voice/calls/{connection:guid}")]
public sealed class VoiceCallController(ICallAllowanceService allowances, IDialogSessionRepository sessions,
    ITtsRouter tts, TimeProvider clock) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Open(string sessionId, Guid connection, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var account))
        {
            return Unauthorized();
        }

        if (!tts.IsConfigured)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        if (!ObjectId.TryParse(sessionId, out _))
        {
            return NotFound();
        }

        var session = await sessions.FindForUserAsync(sessionId, account, cancellationToken);
        if (session?.Status != DialogSessionStatus.Active)
        {
            return NotFound();
        }

        return await ConnectAsync(account, sessionId, connection, false, cancellationToken);
    }

    [HttpPost("/dialog/voice/exercises/{sessionId:guid}/calls/{connection:guid}")]
    public async Task<IActionResult> OpenExercise(Guid sessionId, Guid connection, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var account))
        {
            return Unauthorized();
        }

        if (!tts.IsConfigured)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        return await ConnectAsync(account, sessionId.ToString(), connection, false, cancellationToken);
    }

    [HttpGet("/dialog/voice/exercises/{sessionId:guid}/calls/{connection:guid}")]
    public async Task<IActionResult> ReadExercise(Guid sessionId, Guid connection, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var account))
        {
            return Unauthorized();
        }

        var allowance = await allowances.ReadAsync(account, cancellationToken);
        var now = clock.GetUtcNow().ToUnixTimeMilliseconds();
        return Ok(new
        {
            remainingMs = allowance.Remaining(now),
            connected = allowance.IsLive(now) && allowance.Connection == connection.ToString() && allowance.Session == sessionId.ToString()
        });
    }

    [HttpPut]
    [HttpPut("/dialog/voice/exercises/{sessionId:guid}/calls/{connection:guid}")]
    public async Task<IActionResult> Renew(string sessionId, Guid connection, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var account))
        {
            return Unauthorized();
        }

        return await ConnectAsync(account, sessionId, connection, true, cancellationToken);
    }

    [HttpDelete]
    [HttpDelete("/dialog/voice/exercises/{sessionId:guid}/calls/{connection:guid}")]
    public async Task<IActionResult> Close(string sessionId, Guid connection, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var account))
        {
            return Unauthorized();
        }

        await allowances.DisconnectAsync(account, sessionId, connection, cancellationToken);
        return NoContent();
    }

    private async Task<IActionResult> ConnectAsync(Guid account, string sessionId, Guid connection, bool renew,
        CancellationToken cancellationToken)
    {
        try
        {
            var lease = await allowances.ConnectAsync(account, sessionId, connection, renew, cancellationToken);
            if (lease is null)
            {
                return Conflict();
            }

            var now = clock.GetUtcNow().ToUnixTimeMilliseconds();
            return Ok(new { remainingMs = lease.Remaining(now), leaseMs = Math.Max(0, lease.Until - now) });
        }
        catch (VoiceUsageLimitException exception)
        {
            return StatusCode(StatusCodes.Status429TooManyRequests, new { period = exception.Period, limitSeconds = exception.LimitSeconds });
        }
    }
}
