using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NUnit.Framework;
using Sellevate.Analytics.Features.Funnels.Eventing;
using Sellevate.Analytics.Features.Funnels.Models;
using Sellevate.Analytics.Features.Funnels.Services.Abstract;
using Sellevate.Analytics.Features.Presence.Services.Abstract;
using Sellevate.Analytics.Infrastructure.Metrics;
using Sellevate.BuildingBlocks.Contracts.Gamification;
using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.DependencyInjection;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;
using StackExchange.Redis;
using StackExchange.Redis.KeyspaceIsolation;

namespace Sellevate.Analytics.Tests.Integration;

/// <summary>Exercise the module's actual local subscriptions and Redis commands in an isolated keyspace.</summary>
[TestFixture]
[Category("Integration")]
public sealed class AnalyticsRedisTests
{
    private const int Database = 14;
    private readonly Guid _organization = Guid.NewGuid();
    private readonly Guid _user = Guid.NewGuid();
    private ConnectionMultiplexer _connection = null!;
    private IDatabase _database = null!;
    private string _prefix = null!;
    private ServiceProvider _services = null!;
    private IIdentityNotifications _identity = null!;
    private IGamificationRecovery _rewards = null!;
    private IMonolithActivation _activation = null!;

    [OneTimeSetUp]
    public async Task ConnectAsync()
    {
        var port = Environment.GetEnvironmentVariable("LOCAL_ANALYTICS_REDIS_PORT")
            ?? Environment.GetEnvironmentVariable("LOCAL_REDIS_PORT") ?? "6379";
        _connection = await ConnectionMultiplexer.ConnectAsync(
            $"127.0.0.1:{port},defaultDatabase={Database},abortConnect=true,connectTimeout=2500,connectRetry=0");
    }

    [OneTimeTearDown]
    public void Disconnect() => _connection?.Dispose();

    [SetUp]
    public void SetUp()
    {
        _prefix = $"test:analytics:{Guid.NewGuid():N}:";
        _database = _connection.GetDatabase().WithKeyPrefix(_prefix);
        var redis = Substitute.For<IConnectionMultiplexer>();
        redis.IsConnected.Returns(true);
        redis.GetDatabase().Returns(_database);
        _activation = Substitute.For<IMonolithActivation>();
        _activation.SinceUtc.Returns(DateTime.UtcNow.AddHours(-2));
        _identity = Substitute.For<IIdentityNotifications>();
        _identity.RegisteredAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), null, 500, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<NotificationContact>());
        _rewards = Substitute.For<IGamificationRecovery>();
        var configuration = new ConfigurationBuilder().Build();
        _services = new ServiceCollection()
            .AddSellevateTenancy()
            .AddSellevateEventing(configuration)
            .AddSingleton(_activation)
            .AddKeyedSingleton("analytics", redis)
            .AddScoped(services => RequireSystem(services, _identity))
            .AddScoped(services => RequireSystem(services, _rewards))
            .AddAnalyticsModule(configuration, runWorkers: false)
            .AddSingleton<FunnelRecoveryService>()
            .BuildServiceProvider(validateScopes: true);
    }

    private static T RequireSystem<T>(IServiceProvider services, T value)
    {
        services.GetRequiredService<ITenantContext>().IsSystem.Should().BeTrue();
        return value;
    }

    [TearDown]
    public async Task TearDownAsync()
    {
        await _services.DisposeAsync();
        var server = _connection.GetServer(_connection.GetEndPoints()[0]);
        var keys = server.Keys(Database, _prefix + "*").ToArray();
        if (keys.Length > 0)
        {
            await _connection.GetDatabase().KeyDeleteAsync(keys);
        }
    }

    private async Task PublishAsync<T>(string type, T payload, Guid? organizationId)
    {
        await using var scope = _services.CreateAsyncScope();
        if (organizationId is { } tenant)
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(tenant);
        }

        await scope.ServiceProvider.GetRequiredService<IEventPublisher>()
            .PublishAsync(type, payload, organizationId: organizationId);
    }

    [Test]
    public async Task Presence_UpdatesExistingTenantKeysOnTheAnalyticsConnection()
    {
        var otherOrganization = Guid.NewGuid();
        var tracker = _services.GetRequiredService<IPresenceTracker>();
        await _database.SortedSetAddAsync($"org:{_organization:N}:presence:online", _user.ToString(), 1);
        await tracker.MarkSeenAsync(_organization, _user.ToString());
        await tracker.MarkSeenAsync(otherOrganization, _user.ToString());

        (await _database.SortedSetLengthAsync($"org:{_organization:N}:presence:online")).Should().Be(1);
        (await _database.SetContainsAsync("presence:organizations", _organization.ToString("N"))).Should().BeTrue();
        (await tracker.CountOnlineAsync(_organization)).Should().Be(1);
        (await tracker.CountOnlineAcrossAllOrganizationsAsync()).Should().Be(2);
    }

    [Test]
    public async Task Exercise_ConcurrentEnvelopesCountEachAttemptOncePerOrganization()
    {
        var before = AppMetrics.ExercisesCompleted.Value;
        var attempt = new ExerciseCompletedEvent(_user, "spot_mistake", 80, true, Guid.NewGuid());
        await Task.WhenAll(Enumerable.Range(0, 20)
            .Select(_ => PublishAsync(Topics.ExerciseCompleted, attempt, _organization)));
        await PublishAsync(Topics.ExerciseCompleted, attempt with { AttemptId = Guid.NewGuid() }, _organization);
        await PublishAsync(Topics.ExerciseCompleted, attempt, Guid.NewGuid());

        AppMetrics.ExercisesCompleted.Value.Should().Be(before + 3);
        var ttl = await _database.KeyTimeToLiveAsync(
            $"org:{_organization}:idem:analytics-service:exercise.completed:{attempt.AttemptId:N}");
        ttl.Should().BeCloseTo(TimeSpan.FromDays(7), TimeSpan.FromMinutes(1));
    }

    [Test]
    public async Task Assignment_OnlyCountsOriginalIssuesAndDistinctProgressTransitions()
    {
        var issues = AppMetrics.AssignmentsIssued.Value;
        var transitions = AppMetrics.AssignmentProgressTransitions.WithLabels("in_progress");
        var before = transitions.Value;
        var issue = new AssignmentIssuedEvent(Guid.NewGuid(), _user, "Задание", null, null);
        await PublishAsync(Topics.AssignmentIssued, issue with { IsReconciliation = true }, _organization);
        AppMetrics.AssignmentsIssued.Value.Should().Be(issues);

        await PublishAsync(Topics.AssignmentIssued, issue, _organization);
        await PublishAsync(Topics.AssignmentIssued, issue, _organization);
        await PublishAsync(Topics.AssignmentIssued, issue with { UserId = Guid.NewGuid() }, _organization);
        await PublishAsync(Topics.AssignmentIssued, issue with { IsReconciliation = true }, _organization);
        var transition = new AssignmentProgressChangedEvent(
            issue.AssignmentId, _user, "not_started", "in_progress", null, 1);
        await PublishAsync(Topics.AssignmentProgressChanged, transition, _organization);
        await PublishAsync(Topics.AssignmentProgressChanged, transition, _organization);

        transitions.Value.Should().Be(before + 1);
        AppMetrics.AssignmentsIssued.Value.Should().Be(issues + 2);
    }

    [Test]
    public async Task ExistingMarkers_AreRespectedAndNotOverwritten()
    {
        var before = AppMetrics.Registrations.Value;
        var envelope = EventEnvelope.Create(Topics.UserRegistered, new { userId = _user });
        var legacyKey = $"idem:analytics-service:{envelope.EventId:N}";
        await _database.StringSetAsync(legacyKey, "1", TimeSpan.FromHours(1));

        var recorder = _services.GetRequiredService<IFunnelEventRecorder>();
        (await recorder.RecordAsync(envelope)).Should().BeFalse();
        (await recorder.RecordAsync(envelope with { EventId = Guid.NewGuid() })).Should().BeFalse();
        AppMetrics.Registrations.Value.Should().Be(before);
        (await _database.KeyTimeToLiveAsync(legacyKey)).Should().BeCloseTo(TimeSpan.FromHours(1), TimeSpan.FromMinutes(1));
    }

    [Test]
    public async Task Recovery_OverlapsPagesAndLiveEventsWithoutCountingGrantsOrRegistrationsTwice()
    {
        var xp = AppMetrics.ExperiencePointsGranted.Value;
        var registrations = AppMetrics.Registrations.Value;
        var until = DateTime.UtcNow;
        var from = _activation.SinceUtc;
        var cursor = new ActivityCursor(until.AddMinutes(-3), Guid.NewGuid());
        var grant = new RecoveredGrant(_organization, _user, Guid.NewGuid(), 45, "exercise", until.AddMinutes(-1));
        var missed = grant with { GrantId = Guid.NewGuid(), Amount = 15 };
        _rewards.ReadAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), null, 500, Arg.Any<CancellationToken>())
            .Returns(new GamificationRecoveryPage([], [], [], cursor));
        _rewards.ReadAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), cursor, 500, Arg.Any<CancellationToken>())
            .Returns(new GamificationRecoveryPage([grant, missed], [], [], null));
        _identity.RegisteredAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), null, 500, Arg.Any<CancellationToken>())
            .Returns(new[] { new NotificationContact(_user, "", ""), new NotificationContact(Guid.NewGuid(), "", "") });

        await PublishAsync(Topics.UserRegistered, new { userId = _user }, _organization);
        await PublishAsync(Topics.UserRegistered, new { userId = _user }, null);
        await PublishAsync(Topics.XpGranted, grant, _organization);
        var recovery = _services.GetRequiredService<FunnelRecoveryService>();
        await recovery.RecoverAsync(until, default);
        await recovery.RecoverAsync(until.AddMinutes(5), default);

        await _rewards.Received(1).ReadAsync(from, until, null, 500, default);
        await _rewards.Received(1).ReadAsync(from, until, cursor, 500, default);
        await _rewards.Received(1).ReadAsync(until.AddMinutes(-5), until.AddMinutes(5), null, 500, default);
        AppMetrics.ExperiencePointsGranted.Value.Should().Be(xp + 60);
        AppMetrics.Registrations.Value.Should().Be(registrations + 2);
    }

    [Test]
    public async Task Recovery_UsesAtMostOneDayAndOnlyAdvancesAfterSuccess()
    {
        var until = DateTime.UtcNow;
        _activation.SinceUtc.Returns(until.AddDays(-2));
        var recovery = _services.GetRequiredService<FunnelRecoveryService>();
        _rewards.ReadAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), null, 500, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<GamificationRecoveryPage>(new TimeoutException()),
                Task.FromResult(new GamificationRecoveryPage([], [], [], null)));

        var run = () => recovery.RecoverAsync(until, default);
        await run.Should().ThrowAsync<TimeoutException>();
        await recovery.RecoverAsync(until.AddMinutes(5), default);

        await _rewards.Received(1).ReadAsync(until.AddDays(-1), until, null, 500, default);
        await _rewards.Received(1).ReadAsync(until.AddDays(-1).AddMinutes(5), until.AddMinutes(5), null, 500, default);
    }
}
