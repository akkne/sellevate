using Microsoft.EntityFrameworkCore;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.Learning.Common.Constants;
using Sellevate.Learning.Features.Assignments.Models;
using Sellevate.Learning.Features.Assignments.Services.Abstract;
using Sellevate.Learning.Infrastructure.Data;

namespace Sellevate.Learning.Eventing;

internal sealed class AssignmentThresholdHandler : LocalEventHandler
{
    protected override IReadOnlyCollection<string> Topics =>
    [
        BuildingBlocks.Eventing.Topics.DialogEvaluated,
    ];

    /// <summary>
    /// Handles completed work. Direct submissions already check thresholds in the submitting transaction.
    /// </summary>
    protected override async Task HandleAsync(
        EventEnvelope envelope,
        IServiceProvider scopedServices,
        CancellationToken cancellationToken)
    {
        var userId = await RecordDialogScoreAsync(envelope, scopedServices, cancellationToken);

        if (userId is null || userId.Value == Guid.Empty)
        {
            return;
        }

        var evaluator = scopedServices.GetRequiredService<IAssignmentThresholdEvaluator>();

        await evaluator.EvaluateForUserAsync(userId.Value, AssignmentCompletionRuleKinds.DialogScore, cancellationToken);
    }

    /// <summary>
    /// The same completed MongoDB session may be retried concurrently after a lost response. Lock before
    /// the existence check so neither request races the unique index. A delayed grade belongs to the
    /// assignment active at its UTC evaluation time. Older payloads only supply the envelope timestamp.
    /// </summary>
    private static async Task<Guid?> RecordDialogScoreAsync(
        EventEnvelope envelope,
        IServiceProvider scopedServices,
        CancellationToken cancellationToken)
    {
        var payload = envelope.DataAs<DialogEvaluatedEvent>();
        if (payload is null || payload.UserId == Guid.Empty || string.IsNullOrWhiteSpace(payload.SessionId))
        {
            return null;
        }

        var databaseContext = scopedServices.GetRequiredService<LearningDbContext>();
        var sessionId = payload.SessionId.Trim();

        await using var tenantScope = await TenantTransactionScope.BeginWriteAsync(databaseContext, cancellationToken);

        if (databaseContext.Database.IsNpgsql())
        {
            var key = $"learning.dialog:{envelope.OrganizationId:D}:{payload.UserId:D}:{sessionId}";
            await databaseContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
        }

        var alreadyRecorded = await databaseContext.UserDialogScores
            .AnyAsync(
                score => score.OrganizationId == envelope.OrganizationId
                    && score.UserId == payload.UserId && score.SessionId == sessionId,
                cancellationToken);

        if (alreadyRecorded)
        {
            return null;
        }

        var evaluatedAt = payload.EvaluatedAt ?? envelope.OccurredAt.UtcDateTime;
        databaseContext.UserDialogScores.Add(new UserDialogScore
        {
            Id = Guid.NewGuid(),
            UserId = payload.UserId,
            SessionId = sessionId,
            DialogModeKey = string.IsNullOrWhiteSpace(payload.ModeKey) ? string.Empty : payload.ModeKey.Trim(),
            DialogModeId = payload.ModeId,
            Score = Math.Clamp(payload.QualityScore, 0, 100),
            EvaluatedAt = evaluatedAt.Kind == DateTimeKind.Local
                ? evaluatedAt.ToUniversalTime()
                : DateTime.SpecifyKind(evaluatedAt, DateTimeKind.Utc),
        });

        await databaseContext.SaveChangesAsync(cancellationToken);
        await tenantScope.CommitAsync(cancellationToken);

        return payload.UserId;
    }
}
