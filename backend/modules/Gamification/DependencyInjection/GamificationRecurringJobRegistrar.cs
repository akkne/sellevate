using Hangfire;
using Microsoft.Extensions.Options;
using Sellevate.Gamification.Common.Constants;
using Sellevate.Gamification.Features.Gamification;
using Sellevate.Gamification.Features.League;
using Sellevate.Gamification.Infrastructure.Configuration;

namespace Sellevate.Gamification.DependencyInjection;

/// <summary>Update existing identifiers before the Hangfire server takes jobs from the transferred schema.</summary>
internal sealed class GamificationRecurringJobRegistrar(
    IRecurringJobManager recurringJobManager, IOptions<RecurringJobConfiguration> options) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        var schedules = options.Value;

        recurringJobManager.AddOrUpdate<WeeklyLeagueClosureJob>(
            HangfireJobIdentifiers.WeeklyLeagueClosure,
            weeklyLeagueClosureJob => weeklyLeagueClosureJob.ExecuteAsync(),
            schedules.WeeklyLeagueClosureCron);

        recurringJobManager.AddOrUpdate<StreakResetJob>(
            HangfireJobIdentifiers.DailyStreakReset,
            streakResetJob => streakResetJob.ExecuteAsync(),
            schedules.DailyStreakResetCron);

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
