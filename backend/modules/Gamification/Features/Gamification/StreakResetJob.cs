using Hangfire;
using Microsoft.EntityFrameworkCore;
using Sellevate.Gamification.Features.Gamification.Services.Abstract;
using Sellevate.Gamification.Infrastructure.Data;

namespace Sellevate.Gamification.Features.Gamification;

/// <summary>
/// Reset stale streaks per organization. Continue on an individual failure and report it
/// to Hangfire at the end so a retry can safely revisit just the remaining due work.
/// </summary>
[DisableConcurrentExecution(timeoutInSeconds: 300)]
public sealed class StreakResetJob(
    IServiceScopeFactory scopeFactory,
    ILogger<StreakResetJob> logger)
{
    public async Task ExecuteAsync()
    {
        var organizationIds = await TenantJobScope.EnumerateOrganizationsAsync(
            scopeFactory,
            databaseContext => databaseContext.UserStreaks
                .IgnoreQueryFilters()
                .Where(streak => streak.CurrentStreakDayCount > 0)
                .Select(streak => streak.OrganizationId),
            CancellationToken.None);

        if (organizationIds.Count == 0)
        {
            logger.LogInformation("StreakResetJob: no organization has a live streak.");
            return;
        }

        var totalResetCount = 0;
        var failures = new List<Exception>();
        foreach (var organizationId in organizationIds)
        {
            using var scope = TenantJobScope.ForOrganization(scopeFactory, organizationId);

            try
            {
                var databaseContext = scope.ServiceProvider.GetRequiredService<GamificationDbContext>();
                var streakClock = scope.ServiceProvider.GetRequiredService<IStreakClock>();

                totalResetCount += await ResetStaleStreaksAsync(databaseContext, streakClock, CancellationToken.None);
            }
            catch (Exception exception)
            {
                failures.Add(exception);
                logger.LogError(
                    exception,
                    "StreakResetJob failed for organization {OrganizationId}; other organizations continue",
                    organizationId);
            }
        }

        if (failures.Count > 0)
        {
            throw new AggregateException(failures);
        }

        logger.LogInformation(
            "StreakResetJob: reset {Count} stale streak(s) across {OrganizationCount} organization(s).",
            totalResetCount, organizationIds.Count);
    }

    /// <summary>
    /// The reset itself, for one organization. Takes the already-scoped context rather than reading
    /// a tenant of its own: everything it touches is filtered by the caller's scope, so there is no
    /// organization predicate written out here and no way to write one that disagrees with the
    /// scope. Internal so the unit tests can exercise the rule without a Hangfire server.
    /// </summary>
    /// <remarks>
    /// A concurrent activity may have refreshed the streak since the sweep started. PostgreSQL rechecks
    /// the predicate after acquiring the row lock.
    /// </remarks>
    internal static async Task<int> ResetStaleStreaksAsync(
        GamificationDbContext databaseContext,
        IStreakClock streakClock,
        CancellationToken cancellationToken)
    {
        await using var scope = await TenantTransactionScope.BeginWriteAsync(databaseContext, cancellationToken);
        var yesterday = streakClock.Today().AddDays(-1);
        var stale = databaseContext.UserStreaks
            .Where(streak => streak.CurrentStreakDayCount > 0
                && (streak.LastActivityDate == null || streak.LastActivityDate < yesterday));

        if (databaseContext.Database.IsRelational())
        {
            var count = await stale.ExecuteUpdateAsync(
                update => update.SetProperty(streak => streak.CurrentStreakDayCount, 0), cancellationToken);
            await scope.CommitAsync(cancellationToken);
            return count;
        }

        var staleStreaks = await stale.ToListAsync(cancellationToken);
        foreach (var streak in staleStreaks)
        {
            streak.CurrentStreakDayCount = 0;
        }

        await databaseContext.SaveChangesAsync(cancellationToken);
        await scope.CommitAsync(cancellationToken);
        return staleStreaks.Count;
    }
}
