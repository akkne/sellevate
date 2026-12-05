using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Learning.Common.Extensions;
using Sellevate.Learning.Features.SkillTree.Services.Abstract;

namespace Sellevate.Learning.Features.SkillTree.Endpoints;

[ApiController]
[Authorize]
[TenantScoped]
[Route("lessons/{lessonId:guid}/introduction")]
public sealed class CourseIntroductionController(ISkillTreeService skillTreeService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<bool>> IsRequired(Guid lessonId, CancellationToken cancellationToken)
    {
        if (!User.TryResolveUserId(out var userId))
        {
            return Unauthorized();
        }

        return Ok(await skillTreeService.NeedsCourseIntroductionAsync(userId, lessonId, cancellationToken));
    }

    [HttpPut]
    public async Task<IActionResult> Acknowledge(Guid lessonId, CancellationToken cancellationToken)
    {
        if (!User.TryResolveUserId(out var userId))
        {
            return Unauthorized();
        }

        return await skillTreeService.AcknowledgeCourseIntroductionAsync(userId, lessonId, cancellationToken)
            ? NoContent() : NotFound();
    }
}
