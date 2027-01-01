using System.Text.Json;
using Prometheus;
using Sellevate.Analytics.Features.Funnels.Constants;
using Sellevate.Analytics.Features.Funnels.Models;
using Sellevate.Analytics.Features.Funnels.Services.Abstract;
using Sellevate.Analytics.Infrastructure.Metrics;
using Sellevate.BuildingBlocks.Eventing;
using StackExchange.Redis;

namespace Sellevate.Analytics.Features.Funnels.Services.Implementation;

/// <summary>
/// An event can be re-created during recovery. Deduplicate the operation independently of the
/// envelope, while honouring unexpired markers from the previous application. Registrations
/// are global because a single user can join several organizations. Only bounded
/// labels are exported. The process-local counter remains best-effort across process crashes.
/// </summary>
internal sealed class FunnelEventRecorder(
    [FromKeyedServices("analytics")] IConnectionMultiplexer redis) : IFunnelEventRecorder
{
    private static readonly TimeSpan Retention = TimeSpan.FromDays(7);

    private const string ClaimOperation = """
        local known = redis.call('EXISTS', KEYS[1])
        local claimed = redis.call('SET', KEYS[2], '1', 'NX', 'EX', ARGV[1])
        if known == 1 or not claimed then return 0 end
        return 1
        """;

    public async Task<bool> RecordAsync(EventEnvelope envelope, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        cancellationToken.ThrowIfCancellationRequested();

        Increment? increment;
        try
        {
            increment = SelectIncrement(envelope);
        }
        catch (JsonException)
        {
            return false;
        }

        if (increment is null)
        {
            return false;
        }

        if (!redis.IsConnected)
        {
            throw new RedisConnectionException(ConnectionFailureType.UnableToConnect, "Analytics Redis is unavailable.");
        }

        var tenant = envelope.OrganizationId is { } id ? $"org:{id}:" : "";
        var previousKey = $"{tenant}idem:analytics-service:{envelope.EventId:N}";
        var prefix = envelope.Type == Topics.UserRegistered ? "" : tenant;
        var operationKey = $"{prefix}idem:analytics-service:{envelope.Type}:{increment.Operation}";
        var claimed = await redis.GetDatabase().ScriptEvaluateAsync(
            ClaimOperation, [previousKey, operationKey], [(long)Retention.TotalSeconds]);
        if ((long)claimed != 1)
        {
            return false;
        }

        increment.Counter.Inc(increment.Amount);
        return true;
    }

    private sealed record Increment(string Operation, ICounter Counter, int Amount = 1);

    private static Increment? SelectIncrement(EventEnvelope envelope) => envelope.Type switch
    {
        Topics.UserRegistered when envelope.DataAs<UserRegisteredEvent>() is { } user && user.UserId != Guid.Empty =>
            new($"{user.UserId:N}", AppMetrics.Registrations),
        Topics.ExerciseCompleted when envelope.DataAs<ExerciseCompletedEvent>() is { } exercise
            && exercise.AttemptId != Guid.Empty =>
            new($"{exercise.AttemptId:N}", AppMetrics.ExercisesCompleted),
        Topics.XpGranted when envelope.DataAs<ExperiencePointsGrantedEvent>() is { Amount: > 0 } grant
            && grant.GrantId != Guid.Empty =>
            new($"{grant.GrantId:N}", AppMetrics.ExperiencePointsGranted, grant.Amount),
        Topics.AssignmentIssued when envelope.DataAs<AssignmentIssuedEvent>() is { IsReconciliation: false } issue
            && issue.AssignmentId != Guid.Empty && issue.UserId != Guid.Empty =>
            new($"{issue.AssignmentId:N}:{issue.UserId:N}", AppMetrics.AssignmentsIssued),
        Topics.AssignmentProgressChanged when envelope.DataAs<AssignmentProgressChangedEvent>() is { } progress
            && progress.AssignmentId != Guid.Empty && progress.UserId != Guid.Empty
            && AssignmentProgressStatuses.Known.Contains(progress.Status) =>
            new($"{progress.AssignmentId:N}:{progress.UserId:N}:{progress.AttemptCount}:{progress.Status}",
                AppMetrics.AssignmentProgressTransitions.WithLabels(progress.Status)),
        _ => null
    };
}
