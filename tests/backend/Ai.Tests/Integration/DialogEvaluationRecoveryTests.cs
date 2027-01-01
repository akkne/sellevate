using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MongoDB.Driver;
using NSubstitute;
using NUnit.Framework;
using Sellevate.Ai.Eventing;
using Sellevate.Ai.Features.Dialog.Models;
using Sellevate.Ai.Features.Dialog.Services.Abstract;
using Sellevate.Ai.Features.Dialog.Services.Implementation;
using Sellevate.Ai.Infrastructure.Mongo;
using Sellevate.Ai.Tests.Helpers;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Ai.Tests.Integration;

[TestFixture]
[Category("Integration")]
internal sealed class DialogEvaluationRecoveryTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Publisher(ITenantContext tenant, DialogEvaluationRecoveryTests owner) : IDialogEventPublisher
    {
        public Task PublishEvaluatedAsync(DialogEvaluatedEvent payload, CancellationToken cancellationToken = default)
        {
            owner._calls.Add((tenant, payload));
            return owner._publish(payload, cancellationToken);
        }
    }

    private readonly Clock _clock = new();
    private readonly List<(ITenantContext Tenant, DialogEvaluatedEvent Grade)> _calls = [];
    private readonly Guid _organization = Guid.NewGuid();
    private readonly Guid _user = Guid.NewGuid();
    private readonly DateTime _gradedAt = new(2026, 12, 31, 23, 58, 12, DateTimeKind.Utc);
    private Func<DialogEvaluatedEvent, CancellationToken, Task> _publish = null!;
    private MongoClient? _mongo;
    private string _name = null!;
    private MongoDbContext _database = null!;
    private ServiceProvider _host = null!;
    private DialogEvaluationRecovery _worker = null!;
    private IOpenAiChatService _chat = null!;

    [SetUp]
    public async Task SetUp()
    {
        if (!await LocalAiStoreTestSettings.IsMongoReachableAsync())
        {
            Assert.Ignore("MongoDB unavailable");
        }

        _calls.Clear();
        _publish = (_, _) => Task.CompletedTask;
        _name = $"test_ai_recovery_{Guid.NewGuid():N}";
        _mongo = new MongoClient(LocalAiStoreTestSettings.MongoConnectionString());
        var settings = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Mongo:DatabaseName"] = _name }).Build();
        _database = new MongoDbContext(_mongo, settings);
        _chat = Substitute.For<IOpenAiChatService>();
        _host = AiTestHost.Build(runWorkers: true, configure: services =>
        {
            services.AddSingleton(_database);
            services.AddSingleton<TimeProvider>(_clock);
            services.AddSingleton(_chat);
            services.AddScoped<IDialogEventPublisher>(provider => new Publisher(provider.GetRequiredService<ITenantContext>(), this));
        });
        _worker = _host.GetServices<IHostedService>().OfType<DialogEvaluationRecovery>().Single();

        var system = new TenantContext();
        system.EnterSystemMode();
        await new DialogSessionRepository(_database, system, _clock).EnsurePendingIndexAsync(default);
    }

    [TearDown]
    public async Task TearDown()
    {
        if (_mongo is null)
        {
            return;
        }

        await _host.DisposeAsync();
        await _mongo.DropDatabaseAsync(_name);
        _mongo.Dispose();
        _mongo = null;
    }

    private DialogSessionRepository Repository(Guid organization)
    {
        var tenant = new TenantContext();
        tenant.SetOrganization(organization);
        return new DialogSessionRepository(_database, tenant, _clock);
    }

    private async Task<DialogSession> StoreAsync(Guid organization, Guid user, bool pending = true,
        bool? confirmed = true, DialogSessionStatus status = DialogSessionStatus.Completed)
    {
        var session = new DialogSession
        {
            UserId = user,
            BundleId = Guid.NewGuid(),
            ModeId = Guid.NewGuid(),
            Status = status,
            XpEarned = 17,
            CompletedAt = _gradedAt,
            Feedback = new DialogFeedback
            {
                Content = "Разбор",
                Summary = "Задача",
                ScoreConfirmed = confirmed,
                Score = 8,
                GeneratedAt = _gradedAt,
                PendingEvaluation = pending ? new PendingDialogEvaluation("mode", 29) : null,
            }
        };
        await Repository(organization).InsertAsync(session);
        return session;
    }

    private async Task<PendingDialogEvaluation?> PendingAsync(DialogSession session)
        => (await Repository(session.OrganizationId).FindForCompletionAsync(session.Id, session.UserId))!.Feedback!.PendingEvaluation;

    [Test]
    public async Task Recovery_uses_a_fresh_owner_scope_and_only_replays_pending_confirmed_grades()
    {
        var own = await StoreAsync(_organization, _user);
        var personal = await StoreAsync(_user, _user);
        await StoreAsync(_organization, _user, pending: false, confirmed: null);
        await StoreAsync(_organization, _user, pending: false);
        await StoreAsync(_organization, _user, confirmed: false);
        await StoreAsync(_organization, _user, status: DialogSessionStatus.Active);
        await StoreAsync(_organization, Guid.Empty);

        var forbidden = () => Repository(_organization).FindPendingAsync(null, 32, default);
        await forbidden.Should().ThrowAsync<InvalidOperationException>();
        await _worker.ReconcileAsync(default);
        await _worker.ReconcileAsync(default);

        _calls.Should().HaveCount(2);
        _calls[0].Tenant.Should().NotBeSameAs(_calls[1].Tenant);
        foreach (var session in new[] { own, personal })
        {
            var (tenant, grade) = _calls.Single(item => item.Grade.SessionId == session.Id);
            tenant.IsSystem.Should().BeFalse();
            tenant.IsPlatformWide.Should().BeFalse();
            tenant.OrganizationId.Should().Be(session.OrganizationId);
            grade.Should().Be(new DialogEvaluatedEvent(_user, session.Id, session.BundleId, session.ModeId, 29, 17,
                "mode", 80, _gradedAt));
            grade.EvaluatedAt!.Value.Kind.Should().Be(DateTimeKind.Utc);
            (await PendingAsync(session)).Should().BeNull();
        }

        _chat.ReceivedCalls().Should().BeEmpty();
    }

    [Test]
    public async Task An_in_flight_worker_excludes_manual_completion_and_deletion_without_regenerating_feedback()
    {
        var session = await StoreAsync(_organization, _user);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _publish = (_, token) =>
        {
            started.TrySetResult();
            return resume.Task.WaitAsync(token);
        };

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var running = _worker.ReconcileAsync(timeout.Token);
        await using var scope = _host.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(_organization);
        var dialog = scope.ServiceProvider.GetRequiredService<IDialogService>();
        var retry = () => dialog.CompleteSessionAsync(session.Id, _user, timeout.Token);
        var delete = () => dialog.DeleteSessionAsync(session.Id, _user, timeout.Token);
        try
        {
            await started.Task.WaitAsync(timeout.Token);
            await retry.Should().ThrowAsync<DialogEvaluationPendingException>();
            await delete.Should().ThrowAsync<DialogEvaluationPendingException>();
            (await PendingAsync(session)).Should().NotBeNull();
        }
        finally
        {
            resume.TrySetResult();
            await running;
        }

        (await retry())!.XpEarned.Should().Be(17);
        (await delete()).Should().BeTrue();
        _calls.Should().ContainSingle();
        _chat.ReceivedCalls().Should().BeEmpty();
    }

    [Test]
    public async Task Expiration_allows_a_new_claim_and_the_previous_owner_cannot_change_it()
    {
        var session = await StoreAsync(_organization, _user);
        var repository = Repository(_organization);
        (await repository.TryClaimEvaluationAsync(session.Id, _user, "expired")).Should().NotBeNull();
        await _worker.ReconcileAsync(default);
        _calls.Should().BeEmpty();

        _clock.Now = _clock.Now.AddMinutes(3);
        (await repository.TryClaimEvaluationAsync(session.Id, _user, "replacement")).Should().NotBeNull();
        await repository.ReleaseEvaluationClaimAsync(session.Id, _user, "expired");
        (await repository.MarkEvaluationAppliedAsync(session.Id, _user, "expired")).Should().BeFalse();
        (await PendingAsync(session))!.ClaimId.Should().Be("replacement");

        _clock.Now = _clock.Now.AddMinutes(3);
        await _worker.ReconcileAsync(default);
        _calls.Should().ContainSingle();
        (await PendingAsync(session)).Should().BeNull();
    }

    [Test]
    public async Task A_timeout_does_not_starve_the_next_page_and_shutdown_preserves_an_unacknowledged_grade()
    {
        var first = await StoreAsync(_organization, _user);
        for (var index = 1; index < DialogEvaluationRecovery.BatchSize; index++)
        {
            await StoreAsync(_organization, _user);
        }

        var last = await StoreAsync(Guid.NewGuid(), Guid.NewGuid());
        _publish = (grade, _) => grade.SessionId == first.Id
            ? Task.FromException(new OperationCanceledException("Subscriber timed out"))
            : Task.CompletedTask;
        await _worker.ReconcileAsync(default);
        _calls.Should().HaveCount(DialogEvaluationRecovery.BatchSize);
        (await PendingAsync(first))!.ClaimId.Should().BeNull();
        (await PendingAsync(last)).Should().NotBeNull();
        await _worker.ReconcileAsync(default);
        (await PendingAsync(last)).Should().BeNull();

        using var shutdown = new CancellationTokenSource();
        _publish = (_, token) =>
        {
            shutdown.Cancel();
            return Task.FromCanceled(token);
        };
        var cancelled = () => _worker.ReconcileAsync(shutdown.Token);
        await cancelled.Should().ThrowAsync<OperationCanceledException>();
        (await PendingAsync(first))!.ClaimId.Should().BeNull();
        _publish = (_, _) => Task.CompletedTask;
        await _worker.ReconcileAsync(default);
        (await PendingAsync(first)).Should().BeNull();
        _calls.Where(call => call.Grade.SessionId == first.Id).Select(call => call.Grade)
            .Distinct().Should().ContainSingle();
    }
}
