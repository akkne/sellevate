using Microsoft.EntityFrameworkCore;
using Sellevate.BuildingBlocks.Contracts.Learning;
using Sellevate.Learning.Common.Extensions;
using Sellevate.Learning.Features.Assignments.Services.Abstract;
using Sellevate.Learning.Infrastructure.Data;

namespace Sellevate.Learning;

/// <summary>Read-only projection for AI. No call back into the AI execution pipeline.</summary>
internal sealed class LearningQueries(
    LearningDbContext database,
    IMyAssignmentService assignments,
    IHttpContextAccessor httpContext) : ILearningQueries
{
    public Task<AssignmentPracticeInfo?> GetPracticeContextAsync(
        Guid userId,
        string modeKey,
        CancellationToken cancellationToken = default)
    {
        var principal = httpContext.HttpContext?.User;
        if (database.TenantContext.OrganizationId is null
            || principal?.Identity?.IsAuthenticated != true
            || !principal.TryResolveUserId(out var callerId)
            || callerId == Guid.Empty || callerId != userId)
        {
            return Task.FromResult<AssignmentPracticeInfo?>(null);
        }

        return assignments.GetPracticeContextAsync(userId, modeKey, cancellationToken);
    }

    public async Task<IReadOnlyList<SkillInfo>> GetSkillsAsync(CancellationToken cancellationToken = default)
    {
        await using var scope = await TenantTransactionScope.BeginReadAsync(database, cancellationToken);
        var organizationId = database.TenantContext.OrganizationId;
        return await database.Skills.AsNoTracking()
            .Where(skill => skill.OrganizationId == null || skill.OrganizationId == organizationId)
            .Select(skill => new SkillInfo(skill.Id, skill.IconicName, skill.Title))
            .ToListAsync(cancellationToken);
    }
}
