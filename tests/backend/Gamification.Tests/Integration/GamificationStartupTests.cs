using FluentAssertions;
using Hangfire;
using Hangfire.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Gamification.Common.Constants;
using Sellevate.Gamification.DependencyInjection;
using Sellevate.Gamification.Eventing;
using Sellevate.Gamification.Features.Gamification;
using Sellevate.Gamification.Features.Gamification.Models;
using Sellevate.Gamification.Features.League;
using Sellevate.Gamification.Features.League.Models;
using Sellevate.Gamification.Infrastructure.Configuration;
using Sellevate.Gamification.Infrastructure.Data;
using EventTypes = Sellevate.BuildingBlocks.Eventing.Topics;

namespace Sellevate.Gamification.Tests.Integration;

[TestFixture]
[Category("Integration")]
public sealed class GamificationStartupTests : GamificationPostgresFixture
{
    private sealed class WeightListener : LocalEventHandler
    {
        protected override IReadOnlyCollection<string> Topics => [EventTypes.GamificationDialogWeightsUpdated];
        protected override bool RequiresOrganization => false;
        protected override bool AfterCommit => true;
        public List<GamificationDialogWeightsUpdatedEvent> Received { get; } = [];

        protected override Task HandleAsync(EventEnvelope envelope, IServiceProvider scopedServices, CancellationToken cancellationToken)
        {
            Received.Add(envelope.DataAs<GamificationDialogWeightsUpdatedEvent>()!);
            return Task.CompletedTask;
        }
    }

    [Test]
    public async Task StartingWithoutWorkers_RestoresScoringWeights_AndDoesNotInstallHangfire()
    {
        var listener = new WeightListener();
        await using var provider = CreateProvider(false, listener);
        await WithTenantAsync(provider, Guid.NewGuid(), async database =>
        {
            database.GamificationSettings.Add(new GamificationSettings
            {
                DialogWeightConfidence = 30,
                DialogWeightStructure = 15,
                DialogWeightObjection = 45,
                DialogWeightGoal = 10,
                DialogXpMultiplier = 1.75,
            });
            await database.SaveChangesAsync();
        });

        provider.GetService<IRecurringJobManager>().Should().BeNull();
        var startup = provider.GetServices<IHostedService>().OfType<DialogWeightsInitializer>().Single();
        await startup.StartAsync(CancellationToken.None);

        listener.Received.Should().Equal(new GamificationDialogWeightsUpdatedEvent(30, 15, 45, 10, 1.75));
    }

    [Test]
    public async Task Hangfire_ResumesBothOriginalSchedules_AndCanDeserializeExistingJobs()
    {
        await using var provider = CreateProvider(runWorkers: true);
        var registrar = provider.GetServices<IHostedService>().OfType<GamificationRecurringJobRegistrar>().Single();
        await registrar.StartAsync(CancellationToken.None);
        await registrar.StartAsync(CancellationToken.None);

        using var connection = provider.GetRequiredService<JobStorage>().GetConnection();
        var jobs = connection.GetRecurringJobs();
        jobs.Should().HaveCount(2);
        var daily = jobs.Single(job => job.Id == HangfireJobIdentifiers.DailyStreakReset);
        daily.Cron.Should().Be(RecurringJobConfiguration.DefaultDailyStreakResetCron);
        daily.Job.Type.Should().Be(typeof(StreakResetJob));
        var weekly = jobs.Single(job => job.Id == HangfireJobIdentifiers.WeeklyLeagueClosure);
        weekly.Cron.Should().Be(RecurringJobConfiguration.DefaultWeeklyLeagueClosureCron);
        weekly.Job.Type.Should().Be(typeof(WeeklyLeagueClosureJob));

        foreach (var legacyType in new[]
        {
            "Sellevate.Gamification.Features.Gamification.StreakResetJob",
            "Sellevate.Gamification.Features.League.WeeklyLeagueClosureJob",
        })
        {
            var invocation = new InvocationData(
                legacyType + ", Sellevate.Gamification, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null",
                "ExecuteAsync", "[]", "[]", "default");
            var job = invocation.DeserializeJob();
            job.Type.FullName.Should().Be(legacyType);
            await using var scope = provider.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService(job.Type).Should().BeOfType(job.Type);
        }
    }

    [Test]
    public async Task Jobs_UseSystemScopeToFindTenants_AndAdvanceEachDuePeriodOnlyOnce()
    {
        await using var provider = CreateProvider();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var orgA = Guid.NewGuid();
        var orgB = Guid.NewGuid();
        foreach (var organization in new[] { orgA, orgB })
        {
            await WithTenantAsync(provider, organization, async database =>
            {
                var end = organization == orgA ? today.AddDays(-1) : today.AddDays(2);
                database.LeagueSettings.Add(new LeagueSettings
                {
                    CurrentPeriodStartDate = end.AddDays(-6),
                    CurrentPeriodEndsAt = new DateTimeOffset(end.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc)),
                });
                database.UserStreaks.Add(new UserStreak
                {
                    Id = Guid.NewGuid(),
                    UserId = Guid.NewGuid(),
                    CurrentStreakDayCount = 8,
                    LongestStreakDayCount = 11,
                    LastActivityDate = organization == orgA ? today.AddDays(-2) : today,
                });
                await database.SaveChangesAsync();
            });
        }

        await using var jobs = provider.CreateAsyncScope();
        var reset = jobs.ServiceProvider.GetRequiredService<StreakResetJob>();
        var rollover = jobs.ServiceProvider.GetRequiredService<WeeklyLeagueClosureJob>();
        await Task.WhenAll(reset.ExecuteAsync(), reset.ExecuteAsync(), rollover.ExecuteAsync(), rollover.ExecuteAsync());

        foreach (var organization in new[] { orgA, orgB })
        {
            await WithTenantAsync(provider, organization, async database =>
            {
                var streak = await database.UserStreaks.SingleAsync();
                streak.LongestStreakDayCount.Should().Be(11);
                streak.CurrentStreakDayCount.Should().Be(organization == orgA ? 0 : 8);
                var settings = await database.LeagueSettings.SingleAsync();
                settings.CurrentPeriodStartDate.Should().Be(organization == orgA ? today : today.AddDays(-4));
            });
        }
    }
}
