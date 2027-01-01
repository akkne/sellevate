using Microsoft.Extensions.Options;
using Sellevate.Ai.Features.Dialog.Models;
using Sellevate.BuildingBlocks.Contracts.Learning;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Ai.Infrastructure.Learning;

internal sealed class AssignmentPracticeContextClient(
    ILearningQueries learning,
    ITenantContext tenant,
    IOptions<AiLearningLookupOptions> options,
    ILogger<AssignmentPracticeContextClient> logger) : IAssignmentPracticeContextClient
{
    public async Task<AssignmentPracticeContext?> GetPracticeContextAsync(
        Guid userId,
        string dialogModeKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (tenant.OrganizationId is null || userId == Guid.Empty || string.IsNullOrWhiteSpace(dialogModeKey))
        {
            return null;
        }

        try
        {
            using var deadline = options.Value.CreateDeadline(cancellationToken);
            var context = await learning.GetPracticeContextAsync(userId, dialogModeKey, deadline.Token);
            if (context is null || context.AssignmentId == Guid.Empty)
            {
                return null;
            }

            return new AssignmentPracticeContext
            {
                AssignmentId = context.AssignmentId,
                Title = context.Title,
                Goal = context.Goal,
                PersonaName = context.PersonaName,
                PersonaPosition = context.PersonaPosition,
                PersonaPersonality = context.PersonaPersonality,
                PersonaDifficulty = context.PersonaDifficulty,
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception,
                "The assignment context for mode {ModeKey} could not be read. The conversation starts without one.",
                dialogModeKey);
            return null;
        }
    }
}
