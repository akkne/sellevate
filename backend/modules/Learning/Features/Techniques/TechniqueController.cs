using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Learning.Common.Extensions;
using Sellevate.Learning.Features.Techniques.Models;
using Sellevate.Learning.Infrastructure.Ai;

namespace Sellevate.Learning.Features.Techniques;

[ApiController]
[TenantScoped]
[Authorize]
public sealed class TechniqueController(GuidebookWorkspace workspace, ILogger<TechniqueController> logger) : ControllerBase
{
    [HttpGet("techniques")]
    public async Task<ActionResult<IReadOnlyList<TechniqueCardDto>>> GetTechniques(
        [FromQuery] string? skill,
        [FromQuery] string? search,
        [FromQuery(Name = "tag")] string[]? tag,
        CancellationToken cancellationToken)
    {
        if (!TrySelectLearner(out var currentUserId))
        {
            return Unauthorized();
        }

        var cards = await workspace.Library.GetTechniqueCardsAsync(
            currentUserId, skill, search, tag, cancellationToken);
        return Ok(cards);
    }

    [HttpGet("techniques/meta")]
    public async Task<ActionResult<TechniqueMetaDto>> GetTechniqueMeta(
        CancellationToken cancellationToken)
    {
        if (!TrySelectLearner(out var currentUserId))
        {
            return Unauthorized();
        }

        var meta = await workspace.Library.GetTechniqueMetaAsync(currentUserId, cancellationToken);
        return Ok(meta);
    }

    [HttpGet("techniques/{slug}")]
    public async Task<ActionResult<TechniqueDetailDto>> GetTechnique(
        string slug,
        CancellationToken cancellationToken)
    {
        if (!TrySelectLearner(out var currentUserId))
        {
            return Unauthorized();
        }

        var detail = await workspace.Library.GetTechniqueBySlugAsync(slug, currentUserId, cancellationToken);
        if (detail is null)
        {
            return NotFound();
        }

        return Ok(detail);
    }

    [HttpPost("techniques/{slug}/seen")]
    public async Task<IActionResult> MarkTechniqueSeen(
        string slug,
        CancellationToken cancellationToken)
    {
        if (!TrySelectLearner(out var currentUserId))
        {
            return Unauthorized();
        }


        await workspace.Library.MarkTechniqueSeenAsync(slug, currentUserId, cancellationToken);
        return NoContent();
    }

    [HttpPost("techniques/recommend")]
    public async Task<ActionResult<TechniqueRecommendationDto>> Recommend(
        [FromBody] TechniqueRecommendationRequest request, CancellationToken cancellationToken)
    {
        if (!TrySelectLearner(out var currentUserId))
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await workspace.Recommendations.RecommendAsync(currentUserId, request, cancellationToken));
        }
        catch (OpenAiRateLimitException)
        {
            return StatusCode(StatusCodes.Status429TooManyRequests);
        }
        catch (Exception exception) when (exception is OpenAiException or HttpRequestException or JsonException
            || exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Technique recommendation unavailable");
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }

    private bool TrySelectLearner(out Guid userId)
    {
        if (!User.TryResolveUserId(out userId) || userId == Guid.Empty)
        {
            return false;
        }

        workspace.SelectLearner(userId);
        return true;
    }
}
