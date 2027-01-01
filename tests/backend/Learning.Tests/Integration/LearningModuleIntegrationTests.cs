using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Contracts.Ai;
using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.DependencyInjection;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Learning.Common.Constants;
using Sellevate.Learning.Eventing;
using Sellevate.Learning.Features.Admin;
using Sellevate.Learning.Features.Assignments;
using Sellevate.Learning.Features.Assignments.Models;
using Sellevate.Learning.Features.Assignments.Services.Abstract;
using Sellevate.Learning.Features.Assignments.Services.Implementation;
using Sellevate.Learning.Features.DialogReviews.Models;
using Sellevate.Learning.Infrastructure.Data;
using StackExchange.Redis;

namespace Sellevate.Learning.Tests.Integration;

public partial class LearningTenantIsolationIntegrationTests
{
    [Test]
    public async Task ReplayedDialog_AppliesThresholdAtomicallyWithOtherModules()
    {
        SkipIfPostgresIsNotReachable();
        var user = Guid.NewGuid();
        var assignmentId = await SeedAssignmentAsync(user);
        var probe = new FailingDialogHandler();
        await using var container = BuildLearning(new TestDirectory([]), probe);
        // Old payloads have no evaluatedAt field. Their envelope time remains the event time.
        var payload = new
        {
            UserId = user,
            SessionId = Guid.NewGuid().ToString(),
            BundleId = Guid.NewGuid(),
            ModeId = Guid.NewGuid(),
            RawScore = 2,
            XpEarned = 4,
            ModeKey = "cold-call",
            QualityScore = 86,
        };

        async Task PublishAsync()
        {
            await using var scope = OpenLearning(container);
            await scope.ServiceProvider.GetRequiredService<IEventPublisher>().PublishAsync(
                Topics.DialogEvaluated, payload, organizationId: OrganizationAId);
        }

        async Task AssertProgressAsync(string status, int count)
        {
            await using var context = CreateApplicationContext(OrganizationAId);
            await using var transaction = await context.Database.BeginTransactionAsync();
            var progress = await context.AssignmentProgressRecords.SingleAsync(row => row.AssignmentId == assignmentId);
            progress.Status.Should().Be(status);
            progress.AttemptCount.Should().Be(count);
            (await context.UserDialogScores.CountAsync(score => score.SessionId == payload.SessionId)).Should().Be(count);
        }

        Func<Task> submit = PublishAsync;
        await submit.Should().ThrowAsync<InvalidOperationException>().WithMessage("A required subscriber failed.");
        await AssertProgressAsync(AssignmentProgressStatuses.NotStarted, 0);

        probe.Fail = false;
        await Task.WhenAll(PublishAsync(), PublishAsync());
        await PublishAsync();
        await AssertProgressAsync(AssignmentProgressStatuses.Completed, 1);
    }

    [TestCase(DateTimeKind.Utc)]
    [TestCase(DateTimeKind.Unspecified)]
    [TestCase(DateTimeKind.Local)]
    public async Task DelayedDialog_CountsOnceInItsOriginalWaveOnly(DateTimeKind kind)
    {
        SkipIfPostgresIsNotReachable();
        var user = Guid.NewGuid();
        // One PostgreSQL microsecond separates the grade and the opening of the next wave.
        var evaluatedAt = DateTime.UtcNow.Date.AddDays(-1).AddMicroseconds(123456);
        var original = await SeedWaveAsync(evaluatedAt, null, user);
        var later = await SeedWaveAsync(evaluatedAt.AddMicroseconds(1), original, user);
        var timestamp = kind == DateTimeKind.Local ? evaluatedAt.ToLocalTime() : DateTime.SpecifyKind(evaluatedAt, kind);
        var payload = new DialogEvaluatedEvent(user, Guid.NewGuid().ToString(), Guid.NewGuid(), Guid.NewGuid(),
            RawScore: 2, XpEarned: 4, ModeKey: "cold-call", QualityScore: 86, EvaluatedAt: timestamp);
        await using var container = BuildLearning(new TestDirectory([]), new FailingDialogHandler { Fail = false });

        async Task DeliverAsync(DialogEvaluatedEvent grade)
        {
            await using var scope = OpenLearning(container);
            await scope.ServiceProvider.GetRequiredService<IEventPublisher>().PublishAsync(
                Topics.DialogEvaluated, grade, organizationId: OrganizationAId);
        }

        await DeliverAsync(payload);
        // Losing the acknowledgement must not move this score into the new wave on redelivery.
        await DeliverAsync(payload);
        await DeliverAsync(payload with { EvaluatedAt = null });

        await using var context = CreateApplicationContext(OrganizationAId);
        await using var transaction = await context.Database.BeginTransactionAsync();
        var saved = await context.UserDialogScores.SingleAsync(score => score.SessionId == payload.SessionId);
        saved.EvaluatedAt.Kind.Should().Be(DateTimeKind.Utc);
        saved.EvaluatedAt.Should().Be(evaluatedAt);
        var progress = await context.AssignmentProgressRecords.Where(row => row.UserId == user)
            .ToDictionaryAsync(row => row.AssignmentId);
        progress[original].Status.Should().Be(AssignmentProgressStatuses.Completed);
        progress[original].AttemptCount.Should().Be(1);
        progress[original].FirstOpenedAt.Should().Be(evaluatedAt);
        progress[later].Status.Should().Be(AssignmentProgressStatuses.NotStarted);
        progress[later].AttemptCount.Should().Be(0);
        progress[later].FirstOpenedAt.Should().BeNull();
    }

    [Test]
    public async Task Reminder_SameHeaderAcrossRequests_ReturnsOriginalResultWithoutAnotherDelivery()
    {
        SkipIfPostgresIsNotReachable();
        var recipient = Guid.NewGuid();
        var actor = Guid.NewGuid();
        var assignmentId = await SeedAssignmentAsync(recipient);
        var requestId = Guid.NewGuid();
        var probe = new NotificationProbe();
        await using var container = BuildLearning(new TestDirectory([recipient]), probe);

        async Task<ActionResult<AssignmentReminderResultDto>> RemindAsync(string key, string? audience = null)
        {
            await using var scope = OpenLearning(container);
            var controller = ActivatorUtilities.CreateInstance<AdminAssignmentsController>(scope.ServiceProvider);
            var context = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", actor.ToString())], "Test")),
            };
            context.Request.Headers["Idempotency-Key"] = key;
            controller.ControllerContext = new ControllerContext { HttpContext = context };
            return await controller.Remind(assignmentId, audience, key);
        }

        var expected = new AssignmentReminderResultDto(1, AssignmentReminderScopes.Unfinished);
        var first = await RemindAsync(requestId.ToString());
        first.Result.Should().BeOfType<OkObjectResult>().Which.Value.Should().Be(expected);
        var repeated = await RemindAsync(requestId.ToString().ToUpperInvariant(), AssignmentReminderScopes.Unfinished);
        repeated.Result.Should().BeOfType<OkObjectResult>().Which.Value.Should().Be(expected);
        var changed = await RemindAsync(requestId.ToString(), AssignmentReminderScopes.NotStarted);
        changed.Result.Should().BeOfType<ConflictObjectResult>();

        probe.Notices.Should().ContainSingle().Which.Should().Match<AssignmentReminderEvent>(
            notice => notice.RequestId == requestId && notice.UserId == recipient && notice.AssignmentId == assignmentId);
    }

    [Test]
    public async Task Reminder_ResumesWithTheOriginalRequestAndActiveMembersOnly()
    {
        SkipIfPostgresIsNotReachable();
        var active = Guid.NewGuid();
        var former = Guid.NewGuid();
        var completed = Guid.NewGuid();
        var laterMember = Guid.NewGuid();
        var assignmentId = await SeedAssignmentAsync(active, former, completed, laterMember);
        var members = new TestDirectory([active, former, completed]);
        var probe = new NotificationProbe { Fail = true };
        await using var container = BuildLearning(members, probe);
        var actor = Guid.NewGuid();
        var requestId = Guid.NewGuid();

        async Task<AssignmentReminderResultDto?> RemindAsync(Guid key)
        {
            await using var scope = OpenLearning(container);
            return await scope.ServiceProvider.GetRequiredService<IAssignmentService>()
                .RemindAsync(assignmentId, actor, key);
        }

        (await RemindAsync(requestId))!.NotifiedCount.Should().Be(3);
        probe.Notices.Should().BeEmpty();

        await using (var context = CreateApplicationContext(OrganizationAId))
        {
            await using var transaction = await context.Database.BeginTransactionAsync();
            var request = await context.AssignmentReminderRequests.SingleAsync(row => row.RequestId == requestId);
            request.ProcessedAt.Should().BeNull();
            request.RequestedBy.Should().Be(actor);
            request.RecipientIds.Should().BeEquivalentTo([active, former, completed]);
            await context.AssignmentProgressRecords.Where(row => row.AssignmentId == assignmentId && row.UserId == completed)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(row => row.Status, AssignmentProgressStatuses.Completed)
                    .SetProperty(row => row.AttemptCount, 1)
                    .SetProperty(row => row.BestScore, 95)
                    .SetProperty(row => row.FirstOpenedAt, DateTime.UtcNow)
                    .SetProperty(row => row.CompletedAt, DateTime.UtcNow));
            await transaction.CommitAsync();
        }

        members.Active = [active, completed, laterMember];
        probe.Fail = false;
        var sweep = new AssignmentDeadlineSweepService(container.GetRequiredService<IServiceScopeFactory>(),
            new Activation(DateTime.UtcNow.AddDays(-1)), Options.Create(new AssignmentOptions()), NullLogger<AssignmentDeadlineSweepService>.Instance);
        await sweep.SweepAsync(CancellationToken.None);
        await sweep.SweepAsync(CancellationToken.None);
        (await RemindAsync(requestId))!.NotifiedCount.Should().Be(3);
        probe.Notices.Should().ContainSingle().Which.Should().Match<AssignmentReminderEvent>(
            notice => notice.RequestId == requestId && notice.UserId == active);

        (await RemindAsync(Guid.NewGuid()))!.NotifiedCount.Should().Be(2);
        probe.Notices.Should().HaveCount(3);

        await using var other = CreateApplicationContext(OrganizationBId);
        await using var otherRead = await other.Database.BeginTransactionAsync();
        (await other.AssignmentReminderRequests.IgnoreQueryFilters().AnyAsync(row => row.RequestId == requestId))
            .Should().BeFalse("RLS must protect the audience even without query filters");
    }

    [Test]
    public async Task Reminder_KeyCannotBeReusedByAnotherAuthorOrForAnotherScope()
    {
        SkipIfPostgresIsNotReachable();
        var recipient = Guid.NewGuid();
        var assignmentId = await SeedAssignmentAsync(recipient);
        var probe = new NotificationProbe();
        await using var container = BuildLearning(new TestDirectory([recipient]), probe);
        var actor = Guid.NewGuid();
        var key = Guid.NewGuid();

        async Task SubmitAsync(Guid operatorId, string? audience = null)
        {
            await using var scope = OpenLearning(container);
            await scope.ServiceProvider.GetRequiredService<IAssignmentService>()
                .RemindAsync(assignmentId, operatorId, key, audience);
        }

        await SubmitAsync(actor);
        var other = () => SubmitAsync(Guid.NewGuid());
        var changed = () => SubmitAsync(actor, AssignmentReminderScopes.NotStarted);
        await other.Should().ThrowAsync<AssignmentValidationException>();
        await changed.Should().ThrowAsync<AssignmentValidationException>();
        probe.Notices.Should().ContainSingle();
    }

    [Test]
    public async Task Reconciliation_OnlyUsesRecentFactsAfterActivationAndRetainsOriginalKeys()
    {
        SkipIfPostgresIsNotReachable();
        var learner = Guid.NewGuid();
        var former = Guid.NewGuid();
        var administrator = Guid.NewGuid();
        var recent = await SeedAssignmentAsync(learner, former);
        var historical = await SeedAssignmentAsync(learner);
        var since = DateTime.UtcNow.AddMinutes(-1);

        DialogReviewNote Review(DateTime createdAt, string kind, Guid subject) => new()
        {
            Id = Guid.NewGuid(),
            Kind = kind,
            SubjectUserId = subject,
            AuthorUserId = kind == DialogReviewKinds.ScoreDispute ? subject : administrator,
            SessionId = Guid.NewGuid().ToString(),
            Comment = "Повторите вопрос",
            CreatedAt = createdAt,
            UpdatedAt = createdAt,
        };

        var comment = Review(DateTime.UtcNow, DialogReviewKinds.CoachingNote, learner);
        var dispute = Review(DateTime.UtcNow, DialogReviewKinds.ScoreDispute, learner);
        var resolved = Review(since.AddMinutes(-2), DialogReviewKinds.ScoreDispute, learner);
        resolved.Status = DialogReviewStatuses.Rejected;
        resolved.ResolvedAt = DateTime.UtcNow;
        resolved.ResolvedBy = administrator;
        resolved.Resolution = "Оценка подтверждена";

        await using (var context = CreateApplicationContext(OrganizationAId))
        {
            await using var transaction = await context.Database.BeginTransactionAsync();
            var owned = new[] { recent, historical };
            foreach (var assignment in await context.Assignments.Where(row => owned.Contains(row.Id)).ToListAsync())
            {
                var recorded = assignment.Id == recent ? since.AddSeconds(5) : since.AddMinutes(-2);
                assignment.Deadline = DateTime.UtcNow.AddHours(3);
                assignment.DeadlineNoticeSentAt = recorded.AddSeconds(1);
                await context.AssignmentProgressRecords.Where(row => row.AssignmentId == assignment.Id)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.IssuedAt, recorded));
            }

            context.DialogReviewNotes.AddRange(comment, dispute, resolved,
                Review(since.AddMinutes(-1), DialogReviewKinds.CoachingNote, learner),
                Review(DateTime.UtcNow, DialogReviewKinds.CoachingNote, former));
            await context.SaveChangesAsync();
            await transaction.CommitAsync();
        }

        var probe = new ReconciliationProbe();
        await using var container = BuildLearning(new TestDirectory([learner, administrator], [administrator]), probe);
        var sweep = new AssignmentDeadlineSweepService(container.GetRequiredService<IServiceScopeFactory>(),
            new Activation(since), Options.Create(new AssignmentOptions()), NullLogger<AssignmentDeadlineSweepService>.Instance);
        await sweep.SweepAsync(CancellationToken.None);

        probe.All.Should().HaveCount(6);
        var issue = probe.All.Single(envelope => envelope.Type == Topics.AssignmentIssued).DataAs<AssignmentIssuedEvent>()!;
        issue.IsReconciliation.Should().BeTrue();
        issue.UserId.Should().Be(learner);
        issue.AssignmentId.Should().Be(recent);
        probe.All.Single(envelope => envelope.Type == Topics.AssignmentDeadlineApproaching)
            .DataAs<AssignmentDeadlineApproachingEvent>()!.UserId.Should().Be(learner);
        var digest = probe.All.Single(envelope => envelope.Type == Topics.AssignmentDeadlineDigest)
            .DataAs<AssignmentDeadlineDigestEvent>()!;
        digest.AdministratorUserId.Should().Be(administrator);
        digest.NotStartedCount.Should().Be(1);
        probe.All.Single(envelope => envelope.Type == Topics.DialogReviewCommented)
            .DataAs<DialogReviewCommentedEvent>()!.NoteId.Should().Be(comment.Id);
        probe.All.Single(envelope => envelope.Type == Topics.DialogReviewDisputed)
            .DataAs<DialogReviewDisputedEvent>()!.NoteId.Should().Be(dispute.Id);
        probe.All.Single(envelope => envelope.Type == Topics.DialogReviewResolved)
            .DataAs<DialogReviewResolvedEvent>()!.NoteId.Should().Be(resolved.Id);
    }

    private static Task<Guid> SeedAssignmentAsync(params Guid[] recipients)
        => SeedWaveAsync(DateTime.UtcNow.AddMinutes(-1), null, recipients);

    private static async Task<Guid> SeedWaveAsync(DateTime issuedAt, Guid? original, params Guid[] recipients)
    {
        await using var context = CreateApplicationContext(OrganizationAId);
        await using var transaction = await context.Database.BeginTransactionAsync();
        var assignment = new Assignment
        {
            Id = Guid.NewGuid(),
            Status = AssignmentStatuses.Active,
            Title = "Practice",
            CreatedAt = issuedAt,
            UpdatedAt = issuedAt,
            ActivatedAt = issuedAt,
            RepeatOfAssignmentId = original,
            RepeatWaveIndex = original.HasValue ? 1 : null,
            Content = """{"items":[{"kind":"dialog_scenario","reference":"cold-call","orderIndex":0}]}""",
            CompletionRule = """{"kind":"dialog_score","minimumScore":80,"requiredCount":1}""",
        };
        context.Assignments.Add(assignment);
        context.AssignmentProgressRecords.AddRange(recipients.Select(user =>
            new AssignmentProgress { Id = Guid.NewGuid(), AssignmentId = assignment.Id, UserId = user }));
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
        return assignment.Id;
    }

    private static ServiceProvider BuildLearning(TestDirectory roster, LocalEventHandler probe)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = LocalLearningPostgresTestSettings.ApplicationRoleConnectionString(),
            ["ConnectionStrings:PostgresSystem"] = LocalLearningPostgresTestSettings.AdminConnectionString(
                LocalLearningPostgresTestSettings.TestDatabaseName),
        }).Build();

        var services = new ServiceCollection();
        services.AddHttpContextAccessor();
        services.AddSingleton<IConnectionMultiplexer>(Substitute.For<IConnectionMultiplexer>());
        services.AddSingleton<ILearningAi>(Substitute.For<ILearningAi>());
        services.AddSingleton<IIdentityDirectory>(roster);
        services.AddSellevateTenancy().AddSellevateEventing(configuration);
        services.AddLearningModule(configuration, runWorkers: false);
        services.AddSingleton(probe);
        services.Should().NotContain(item => item.ServiceType == typeof(IHostedService));
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    private static AsyncServiceScope OpenLearning(ServiceProvider container)
    {
        var scope = container.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(OrganizationAId);
        return scope;
    }

    private sealed record Activation(DateTime SinceUtc) : IMonolithActivation;

    private sealed class TestDirectory(Guid[] initial, Guid[]? administrators = null) : IIdentityDirectory
    {
        public Guid[] Active { get; set; } = initial;

        public Task<IdentityRoster> GetRosterAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new IdentityRoster(Active, administrators ?? []));

        public Task<IReadOnlyList<IdentityPerson>> FindFriendsAsync(Guid callerId, string? query, Guid? targetId,
            CancellationToken cancellationToken = default, bool personal = false, bool existingRequest = false)
            => throw new NotSupportedException();
    }

    private sealed class FailingDialogHandler : LocalEventHandler
    {
        public bool Fail { get; set; } = true;
        protected override IReadOnlyCollection<string> Topics => [BuildingBlocks.Eventing.Topics.DialogEvaluated];
        protected override Task HandleAsync(EventEnvelope envelope, IServiceProvider scopedServices, CancellationToken token)
            => Fail ? throw new InvalidOperationException("A required subscriber failed.") : Task.CompletedTask;
    }

    private sealed class ReconciliationProbe : LocalEventHandler
    {
        public List<EventEnvelope> All { get; } = [];
        protected override bool AfterCommit => true;
        protected override IReadOnlyCollection<string> Topics =>
        [
            BuildingBlocks.Eventing.Topics.AssignmentIssued,
            BuildingBlocks.Eventing.Topics.AssignmentDeadlineApproaching,
            BuildingBlocks.Eventing.Topics.AssignmentDeadlineDigest,
            BuildingBlocks.Eventing.Topics.DialogReviewCommented,
            BuildingBlocks.Eventing.Topics.DialogReviewDisputed,
            BuildingBlocks.Eventing.Topics.DialogReviewResolved,
        ];

        protected override Task HandleAsync(EventEnvelope envelope, IServiceProvider scopedServices, CancellationToken token)
        {
            All.Add(envelope);
            return Task.CompletedTask;
        }
    }

    private sealed class NotificationProbe : LocalEventHandler
    {
        public List<AssignmentReminderEvent> Notices { get; } = [];
        public bool Fail { get; set; }
        protected override bool AfterCommit => true;
        protected override IReadOnlyCollection<string> Topics => [BuildingBlocks.Eventing.Topics.AssignmentReminder];

        protected override Task HandleAsync(EventEnvelope envelope, IServiceProvider scopedServices, CancellationToken token)
        {
            envelope.OrganizationId.Should().Be(OrganizationAId);
            if (Fail)
            {
                throw new InvalidOperationException("Notification storage unavailable.");
            }

            Notices.Add(envelope.DataAs<AssignmentReminderEvent>()!);
            return Task.CompletedTask;
        }
    }
}
