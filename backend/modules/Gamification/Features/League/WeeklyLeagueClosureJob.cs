using Hangfire;
using Microsoft.EntityFrameworkCore;
using Sellevate.Gamification.Features.League.Services.Abstract;
using Sellevate.Gamification.Infrastructure.Data;

namespace Sellevate.Gamification.Features.League;

/// <summary>
/// Advance due league periods per organization. Continue on an individual failure and report it
/// to Hangfire at the end so a retry can safely revisit just the remaining due work.
/// </summary>
[DisableConcurrentExecution(timeoutInSeconds: ConcurrencyLockTimeoutSeconds)]
public sealed class WeeklyLeagueClosureJob(
    IServiceScopeFactory scopeFactory,
    ILogger<WeeklyLeagueClosureJob> logger)
{
    /// <summary>
    /// How long a second invocation waits for the running one's lock before giving up. Five minutes
    /// is comfortably longer than a full pass over every organization, so a slow run is queued rather
    /// than dropped.
    /// </summary>
    private const int ConcurrencyLockTimeoutSeconds = 300;

    public async Task ExecuteAsync()
    {
        var organizationIds = await TenantJobScope.EnumerateOrganizationsAsync(
            scopeFactory,
            databaseContext => databaseContext.LeagueSettings
                .IgnoreQueryFilters()
                .Select(settings => settings.OrganizationId),
            CancellationToken.None);

        if (organizationIds.Count == 0)
        {
            logger.LogInformation("WeeklyLeagueClosureJob: no organization has a league period yet.");
            return;
        }

        var failures = new List<Exception>();
        foreach (var organizationId in organizationIds)
        {
            using var scope = TenantJobScope.ForOrganization(scopeFactory, organizationId);

            try
            {
                var leagueService = scope.ServiceProvider.GetRequiredService<ILeagueService>();
                await leagueService.RolloverIfDueAsync();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
                logger.LogError(
                    exception,
                    "WeeklyLeagueClosureJob failed for organization {OrganizationId}; other organizations continue",
                    organizationId);
            }
        }

        if (failures.Count > 0)
        {
            throw new AggregateException(failures);
        }

        logger.LogInformation(
            "WeeklyLeagueClosureJob: checked {OrganizationCount} organization(s) for a due rollover.",
            organizationIds.Count);
    }
}
