using System.Collections.Concurrent;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NSubstitute;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Contracts.Gamification;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Gamification.Common.Constants;
using Sellevate.Gamification.Eventing;
using Sellevate.Gamification.Features.Gamification.Models;
using Sellevate.Gamification.Features.Gamification.Services.Abstract;
using Sellevate.Gamification.Infrastructure.Data;
using EventTypes = Sellevate.BuildingBlocks.Eventing.Topics;

namespace Sellevate.Gamification.Tests.Integration;

[TestFixture]
[Category("Integration")]
public sealed class GamificationModuleTests : GamificationPostgresFixture
{
    private sealed class RecordingHandler : LocalEventHandler
    {
        protected override IReadOnlyCollection<string> Topics =>
            [EventTypes.XpGranted, EventTypes.StreakMilestone, EventTypes.AchievementUnlocked];
        protected override bool AfterCommit => true;
        public ConcurrentQueue<EventEnvelope> Delivered { get; } = new();

        protected override Task HandleAsync(EventEnvelope envelope, IServiceProvider scopedServices, CancellationToken cancellationToken)
        {
            scopedServices.GetRequiredService<ITenantContext>().OrganizationId.Should().Be(envelope.OrganizationId);
            Delivered.Enqueue(envelope);
            return Task.CompletedTask;
        }
    }

    [Test]
    public async Task SingleTenantInsert_IsStampedAndUsesTheRlsSessionSettings()
    {
        await using var provider = CreateProvider();
        var organization = Guid.NewGuid();
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(organization);
        var database = scope.ServiceProvider.GetRequiredService<GamificationDbContext>();
        var streak = new UserStreak { Id = Guid.NewGuid(), UserId = Guid.NewGuid() };
        database.UserStreaks.Add(streak);
        await database.SaveChangesAsync();

        streak.OrganizationId.Should().Be(organization);
        await WithTenantAsync(provider, organization, async scoped =>
            (await scoped.UserStreaks.CountAsync()).Should().Be(1));
    }

    [Test]
    public async Task DialogRetries_PayOnceForEachOrganization_EvenWithDifferentEventIds()
    {
        var effects = new RecordingHandler();
        await using var provider = CreateProvider(false, effects);
        var orgA = Guid.NewGuid();
        var orgB = Guid.NewGuid();
        var dialog = new DialogEvaluatedEvent(Guid.NewGuid(), "651502eb825a107b65ffd056", Guid.NewGuid(), Guid.NewGuid(), 41, 52);

        await Task.WhenAll(Enumerable.Range(0, 4)
            .Select(_ => PublishAsync(provider, orgA, Topics.DialogEvaluated, dialog)));
        await PublishAsync(provider, orgB, Topics.DialogEvaluated, dialog, platform: true);

        foreach (var organization in new[] { orgA, orgB })
        {
            await WithTenantAsync(provider, organization, async database =>
            {
                var activity = await database.CompletedActivities.SingleAsync();
                activity.SubjectId.Should().Be(dialog.SessionId);
                var grant = await database.UserExperiencePointsRecords.SingleAsync();
                grant.Amount.Should().Be(52);
                grant.SourceEventId.Should().Be(activity.Id);
                (await database.UserStreaks.SingleAsync()).CurrentStreakDayCount.Should().Be(1);
            });
        }

        effects.Delivered.Select(effect => effect.OrganizationId).Should().Equal(orgA, orgB);
    }

    /// <summary>A required SQL subscriber fails once, after Gamification has saved inside the shared transaction.</summary>
    private sealed class FailingDialogSubscriber : LocalEventHandler
    {
        protected override IReadOnlyCollection<string> Topics => [EventTypes.DialogEvaluated];
        public List<Guid> EnvelopeIds { get; } = [];

        protected override async Task HandleAsync(EventEnvelope envelope, IServiceProvider scopedServices, CancellationToken cancellationToken)
        {
            EnvelopeIds.Add(envelope.EventId);
            if (EnvelopeIds.Count != 1)
            {
                return;
            }

            var database = scopedServices.GetRequiredService<GamificationDbContext>();
            database.Database.CurrentTransaction.Should().NotBeNull();
            (await database.CompletedActivities.CountAsync(cancellationToken)).Should().Be(1);
            (await database.UserExperiencePointsRecords.CountAsync(cancellationToken)).Should().Be(1);
            await database.Database.ExecuteSqlRawAsync("SELECT 1 / 0", cancellationToken);
        }
    }

    [Test]
    public async Task DialogRecovery_AfterSqlFailureAndLostAcknowledgement_NewEnvelopeIdsStillPayOnlyOnce()
    {
        var organization = Guid.NewGuid();
        var effects = new RecordingHandler();
        var failure = new FailingDialogSubscriber();
        var clock = Substitute.For<IStreakClock>();
        var firstDay = new DateOnly(2027, 1, 1);
        clock.Today().Returns(firstDay);
        await using var provider = CreateProvider(clock, false, failure, effects);
        var dialog = new DialogEvaluatedEvent(Guid.NewGuid(), "651502eb825a107b65ffd057", Guid.NewGuid(), Guid.NewGuid(), 41, 52);

        Func<Task> apply = () => PublishAsync(provider, organization, Topics.DialogEvaluated, dialog);
        (await apply.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(PostgresErrorCodes.DivisionByZero);
        effects.Delivered.Should().BeEmpty();
        await WithTenantAsync(provider, organization, async database =>
        {
            (await database.CompletedActivities.CountAsync()).Should().Be(0);
            (await database.UserExperiencePointsRecords.CountAsync()).Should().Be(0);
            (await database.UserStreaks.CountAsync()).Should().Be(0);
        });

        clock.Today().Returns(firstDay.AddDays(1));
        await apply();
        // SQL committed, but the MongoDB acknowledgement was lost. A later retry must
        // not register attendance for a second day or pay the same dialog again.
        clock.Today().Returns(firstDay.AddDays(2));
        await apply();

        failure.EnvelopeIds.Should().HaveCount(3).And.OnlyHaveUniqueItems();
        var delivered = effects.Delivered.Should().ContainSingle().Which.DataAs<ExperiencePointsGrantedEvent>()!;
        await WithTenantAsync(provider, organization, async database =>
        {
            var activity = await database.CompletedActivities.SingleAsync();
            activity.SubjectId.Should().Be(dialog.SessionId);
            var grant = await database.UserExperiencePointsRecords.SingleAsync();
            grant.ActivityId.Should().Be(activity.Id);
            grant.Id.Should().Be(delivered.GrantId);
            grant.Amount.Should().Be(dialog.XpEarned);
            var streak = await database.UserStreaks.SingleAsync();
            streak.CurrentStreakDayCount.Should().Be(1);
            streak.LastActivityDate.Should().Be(firstDay.AddDays(1));
        });
    }

    [Test]
    public async Task LateDialog_UsesProcessingDayForStreakAndCurrentWindowForRewardReconciliation()
    {
        var organization = Guid.NewGuid();
        var user = Guid.NewGuid();
        var clock = Substitute.For<IStreakClock>();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        clock.Today().Returns(today);
        await using var provider = CreateProvider(clock, false);
        await WithTenantAsync(provider, organization, async database =>
        {
            database.UserStreaks.Add(new UserStreak
            {
                Id = Guid.NewGuid(),
                UserId = user,
                CurrentStreakDayCount = 6,
                LongestStreakDayCount = 6,
                LastActivityDate = today.AddDays(-1),
            });
            await database.SaveChangesAsync();
        });

        var started = DateTime.UtcNow.AddSeconds(-1);
        var evaluatedAt = started.AddDays(-3);
        // Keep the AI payload, including the historical grading time used by Learning.
        var dialog = new
        {
            UserId = user,
            SessionId = "651502eb825a107b65ffd058",
            BundleId = Guid.NewGuid(),
            ModeId = Guid.NewGuid(),
            RawScore = 41,
            XpEarned = 52,
            ModeKey = "training",
            QualityScore = 80,
            EvaluatedAt = evaluatedAt,
        };
        await PublishAsync(provider, organization, Topics.DialogEvaluated, dialog);
        var finished = DateTime.UtcNow.AddSeconds(1);

        await WithTenantAsync(provider, organization, async database =>
        {
            var activity = await database.CompletedActivities.SingleAsync();
            activity.CompletedAt.Should().BeOnOrAfter(started).And.BeBefore(finished);
            var grants = await database.UserExperiencePointsRecords.ToListAsync();
            grants.Should().HaveCount(2).And.OnlyContain(grant =>
                grant.EarnedAt >= started && grant.EarnedAt < finished && grant.ActivityId == activity.Id);
            grants.Single(grant => grant.Source == ExperiencePointsSources.Dialog).Amount.Should().Be(dialog.XpEarned);
            grants.Single(grant => grant.Source == ExperiencePointsSources.StreakBonus).StreakDate.Should().Be(today);
            var streak = await database.UserStreaks.SingleAsync();
            streak.LastActivityDate.Should().Be(today);
            streak.CurrentStreakDayCount.Should().Be(7);
        });

        await using var system = provider.CreateAsyncScope();
        system.ServiceProvider.GetRequiredService<TenantContext>().EnterSystemMode();
        var recovery = system.ServiceProvider.GetRequiredService<IGamificationRecovery>();
        var historical = await recovery.ReadAsync(evaluatedAt, evaluatedAt.AddDays(1));
        historical.Grants.Should().NotContain(grant => grant.UserId == user);
        var current = await recovery.ReadAsync(started, finished);
        current.Grants.Count(grant => grant.UserId == user).Should().Be(2);
        current.Milestones.Single(milestone => milestone.UserId == user).AchievedOn.Should().Be(today);
    }

    [Test]
    public async Task ActivityAndXp_RespectTheOriginatingTransaction_OnlyCommittedWorkTriggersEffects()
    {
        var effects = new RecordingHandler();
        await using var provider = CreateProvider(false, effects);
        var organization = Guid.NewGuid();
        var exercise = new ExerciseCompletedEvent(Guid.NewGuid(), "choose_option", 100, true, Guid.NewGuid());

        await using (var scope = provider.CreateAsyncScope())
        {
            var services = scope.ServiceProvider;
            services.GetRequiredService<TenantContext>().SetOrganization(organization);
            var database = services.GetRequiredService<GamificationDbContext>();
            await using var transaction = await database.Database.BeginTransactionAsync();
            services.GetRequiredService<IModuleEvents>().Raise(Topics.ExerciseCompleted, exercise);
            await database.SaveChangesAsync();

            (await database.CompletedActivities.CountAsync()).Should().Be(1);
            (await database.UserExperiencePointsRecords.CountAsync()).Should().Be(1);
            effects.Delivered.Should().BeEmpty();
            await transaction.RollbackAsync();
        }

        await WithTenantAsync(provider, organization, async database =>
        {
            (await database.CompletedActivities.CountAsync()).Should().Be(0);
            (await database.UserExperiencePointsRecords.CountAsync()).Should().Be(0);
            (await database.UserStreaks.CountAsync()).Should().Be(0);
        });

        await PublishAsync(provider, organization, Topics.ExerciseCompleted, exercise);
        await PublishAsync(provider, organization, Topics.ExerciseCompleted, exercise);
        effects.Delivered.Should().ContainSingle();
        effects.Delivered.Single().DataAs<ExperiencePointsGrantedEvent>()!.Amount.Should().Be(10);
    }

    [Test]
    public async Task ExerciseWithoutStableAttemptIdCannotEarnAReward()
    {
        await using var provider = CreateProvider();
        var organization = Guid.NewGuid();
        var exercise = new ExerciseCompletedEvent(Guid.NewGuid(), "choose_option", 100, true, Guid.Empty);

        Func<Task> command = () => PublishAsync(provider, organization, Topics.ExerciseCompleted, exercise);

        await command.Should().ThrowAsync<InvalidOperationException>();
        await WithTenantAsync(provider, organization, async database =>
            (await database.CompletedActivities.CountAsync()).Should().Be(0));
    }

    [Test]
    public async Task UserReplica_UsesTheSameCommitAsIdentity_AndSupportsGlobalEvents()
    {
        await using var provider = CreateProvider();
        var user = new UserRegisteredEvent(Guid.NewGuid(), "person@example.test", "Мария", "avatar");
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var publisher = services.GetRequiredService<IEventPublisher>();
        var database = services.GetRequiredService<GamificationDbContext>();
        await using (var transaction = await database.Database.BeginTransactionAsync())
        {
            services.GetRequiredService<IModuleEvents>().Raise(Topics.UserRegistered, user);
            await database.SaveChangesAsync();
            (await database.UserReplicas.AnyAsync(row => row.UserId == user.UserId)).Should().BeTrue();
            await transaction.RollbackAsync();
        }

        (await database.UserReplicas.AnyAsync(row => row.UserId == user.UserId)).Should().BeFalse();
        await publisher.PublishAsync(Topics.UserRegistered, user);
        await publisher.PublishAsync(Topics.UserAvatarChanged,
            new UserAvatarChangedEvent(user.UserId, "updated"));
        var replica = await database.UserReplicas.AsNoTracking().SingleAsync(row => row.UserId == user.UserId);
        replica.AvatarKey.Should().Be("updated");
        replica.DisplayName.Should().Be(user.DisplayName);
        await publisher.PublishAsync(Topics.UserDeleted, new UserDeletedEvent(user.UserId));
        (await database.UserReplicas.AnyAsync(row => row.UserId == user.UserId)).Should().BeFalse();
    }
}
