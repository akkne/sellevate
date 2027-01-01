using FluentAssertions;
using NSubstitute;
using NUnit.Framework;
using Sellevate.Analytics.Features.Funnels.Constants;
using Sellevate.Analytics.Features.Funnels.Models;
using Sellevate.Analytics.Features.Funnels.Services.Implementation;
using Sellevate.Analytics.Features.Tracking.Constants;
using Sellevate.Analytics.Infrastructure.Metrics;
using Sellevate.BuildingBlocks.Eventing;
using StackExchange.Redis;

namespace Sellevate.Analytics.Tests.Unit;

[TestFixture]
public class FunnelEventRecorderTests
{
    private static FunnelEventRecorder CreateRecorder()
    {
        var redis = Substitute.For<IConnectionMultiplexer>();
        var database = Substitute.For<IDatabase>();
        redis.IsConnected.Returns(true);
        redis.GetDatabase().Returns(database);
        database.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>())
            .Returns(RedisResult.Create((RedisValue)1));
        return new FunnelEventRecorder(redis);
    }

    [Test]
    public async Task Record_MalformedPayload_DoesNotClaimOperationOrCount()
    {
        var before = AppMetrics.ExperiencePointsGranted.Value;
        var recorder = new FunnelEventRecorder(Substitute.For<IConnectionMultiplexer>());
        var invalidPayload = EventEnvelope.Create(Topics.XpGranted, new { amount = "invalid" });
        var missingGrant = EventEnvelope.Create(Topics.XpGranted, new { userId = Guid.NewGuid(), amount = 5 });

        (await recorder.RecordAsync(invalidPayload)).Should().BeFalse();
        (await recorder.RecordAsync(missingGrant)).Should().BeFalse();
        AppMetrics.ExperiencePointsGranted.Value.Should().Be(before);
    }

    [Test]
    public async Task Record_DisconnectedRedis_ReportsFailureWithoutCounting()
    {
        var before = AppMetrics.Registrations.Value;
        var redis = Substitute.For<IConnectionMultiplexer>();
        var recorder = new FunnelEventRecorder(redis);
        var registration = EventEnvelope.Create(Topics.UserRegistered, new { userId = Guid.NewGuid() });

        var record = () => recorder.RecordAsync(registration);
        await record.Should().ThrowAsync<RedisConnectionException>();

        redis.DidNotReceive().GetDatabase();
        AppMetrics.Registrations.Value.Should().Be(before);
    }

    [Test]
    public async Task Record_UserRegistered_IncrementsRegistrationsCounter()
    {
        var recorder = CreateRecorder();
        var before = AppMetrics.Registrations.Value;
        var envelope = EventEnvelope.Create(
            Topics.UserRegistered,
            new UserRegisteredEvent(Guid.NewGuid(), "person@example.com", "Person", null));

        var wasRecorded = await recorder.RecordAsync(envelope);

        wasRecorded.Should().BeTrue();
        AppMetrics.Registrations.Value.Should().Be(before + 1);
    }

    [Test]
    public async Task Record_ExerciseCompleted_IncrementsExercisesCompletedCounter()
    {
        var recorder = CreateRecorder();
        var before = AppMetrics.ExercisesCompleted.Value;
        var envelope = EventEnvelope.Create(
            Topics.ExerciseCompleted,
            new ExerciseCompletedEvent(Guid.NewGuid(), "spot_mistake", 80, true, Guid.NewGuid()));

        var wasRecorded = await recorder.RecordAsync(envelope);

        wasRecorded.Should().BeTrue();
        AppMetrics.ExercisesCompleted.Value.Should().Be(before + 1);
    }

    [Test]
    public async Task Record_ExperiencePointsGranted_IncrementsCounterByAmount()
    {
        var recorder = CreateRecorder();
        var before = AppMetrics.ExperiencePointsGranted.Value;
        var envelope = EventEnvelope.Create(
            Topics.XpGranted,
            new ExperiencePointsGrantedEvent(Guid.NewGuid(), 42, "exercise", Guid.NewGuid()));

        var wasRecorded = await recorder.RecordAsync(envelope);

        wasRecorded.Should().BeTrue();
        AppMetrics.ExperiencePointsGranted.Value.Should().Be(before + 42);
    }

    [Test]
    public async Task Record_UnrelatedEventType_ReturnsFalseAndDoesNotThrow()
    {
        var recorder = CreateRecorder();
        var envelope = EventEnvelope.Create(Topics.DialogEvaluated, new { irrelevant = true });

        var wasRecorded = await recorder.RecordAsync(envelope);

        wasRecorded.Should().BeFalse();
    }

    /// <summary>
    /// A negative or zero amount must be silently ignored — not forwarded to <c>Counter.Inc()</c>,
    /// which only accepts non-negative increments.
    /// </summary>
    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(-1000)]
    public async Task Record_XpGrantedWithNonPositiveAmount_ReturnsFalseWithoutThrowingOrIncrementingCounter(int amount)
    {
        var recorder = CreateRecorder();
        var before = AppMetrics.ExperiencePointsGranted.Value;
        var envelope = EventEnvelope.Create(
            Topics.XpGranted,
            new ExperiencePointsGrantedEvent(Guid.NewGuid(), amount, "exercise", Guid.NewGuid()));

        var wasRecorded = await recorder.RecordAsync(envelope);
        wasRecorded.Should().BeFalse();
        AppMetrics.ExperiencePointsGranted.Value.Should().Be(before);
    }

    [TestCase("in_reviewww")]
    [TestCase("NOT_STARTED")]
    [TestCase("completed ")]
    [TestCase("archived")]
    public async Task Record_AssignmentProgressWithUnknownStatus_ReturnsFalseWithoutCountingIt(string status)
    {
        var recorder = CreateRecorder();
        var envelope = EventEnvelope.Create(
            Topics.AssignmentProgressChanged,
            new AssignmentProgressChangedEvent(
                Guid.NewGuid(), Guid.NewGuid(), "not_started", status, BestScore: null, AttemptCount: 1));

        var wasRecorded = await recorder.RecordAsync(envelope);

        wasRecorded.Should().BeFalse();
    }

    [TestCase("")]
    [TestCase("   ")]
    public async Task Record_AssignmentProgressWithBlankStatus_ReturnsFalse(string status)
    {
        var recorder = CreateRecorder();
        var envelope = EventEnvelope.Create(
            Topics.AssignmentProgressChanged,
            new AssignmentProgressChangedEvent(
                Guid.NewGuid(), Guid.NewGuid(), "not_started", status, BestScore: null, AttemptCount: 1));

        (await recorder.RecordAsync(envelope)).Should().BeFalse();
    }

    /// <summary>
    /// The mirror of the rule above: each of the four known statuses is counted, under its own label.
    /// Without this the guard could be tightened into refusing everything and no test would notice.
    /// </summary>
    [TestCase("not_started")]
    [TestCase("in_progress")]
    [TestCase("completed")]
    [TestCase("failed_threshold")]
    public async Task Record_AssignmentProgressWithKnownStatus_CountsItUnderThatStatusLabel(string status)
    {
        var recorder = CreateRecorder();
        var before = AppMetrics.AssignmentProgressTransitions.WithLabels(status).Value;
        var envelope = EventEnvelope.Create(
            Topics.AssignmentProgressChanged,
            new AssignmentProgressChangedEvent(
                Guid.NewGuid(), Guid.NewGuid(), "not_started", status, BestScore: 90, AttemptCount: 2));

        var wasRecorded = await recorder.RecordAsync(envelope);

        wasRecorded.Should().BeTrue();
        AppMetrics.AssignmentProgressTransitions.WithLabels(status).Value.Should().Be(before + 1);
    }

    /// <summary>
    /// The copied list must stay exactly the four values Learning publishes. If it ever gains a
    /// fifth locally, the funnel starts counting a status the producer never sends; if it loses one, a
    /// real transition stops being counted and the drop is silent by design.
    /// </summary>
    [Test]
    public void The_copied_status_vocabulary_is_exactly_the_four_learning_service_publishes()
    {
        AssignmentProgressStatuses.Known.Should().BeEquivalentTo(
            ["not_started", "in_progress", "completed", "failed_threshold"]);
    }

    /// <summary>
    /// AN3(c) — keep Prometheus label cardinality bounded. The tracked-event sets map directly to
    /// label values in Prometheus counters; unbounded growth causes memory pressure and query
    /// fan-out. The cap is intentionally generous to allow natural growth while catching accidental
    /// bulk additions.
    /// </summary>
    private const int MaxAllowedLabelCardinality = 50;

    [Test]
    public void TrackedEvents_EventsSet_IsUnderCardinalityCap()
    {
        TrackedEvents.Events.Count.Should().BeLessThan(MaxAllowedLabelCardinality,
            because: "app_events_total uses 'event' as a Prometheus label; " +
                     "unbounded label cardinality causes memory pressure and slow queries");
    }

    [Test]
    public void TrackedEvents_PagesSet_IsUnderCardinalityCap()
    {
        TrackedEvents.Pages.Count.Should().BeLessThan(MaxAllowedLabelCardinality,
            because: "app_page_views_total and app_events_total use 'page' as a Prometheus label; " +
                     "unbounded label cardinality causes memory pressure and slow queries");
    }
}
