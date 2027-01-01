using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Company.Infrastructure.Data;

namespace Sellevate.Company.Features.Companies.FollowUpReminders;

/// <summary>
/// Find tenants with due reminders through the system connection. Each delivery uses a fresh
/// scope with the ordinary application connection and that tenant's RLS policy.
/// </summary>
internal sealed class FollowUpReminderBackgroundService(
    IServiceScopeFactory scopeFactory,
    IOptions<FollowUpReminderOptions> options,
    ILogger<FollowUpReminderBackgroundService> logger) : BackgroundService
{
    private const int MinimumPollIntervalMinutes = 1;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMinutes(
            Math.Max(MinimumPollIntervalMinutes, options.Value.PollIntervalMinutes));
        using var timer = new PeriodicTimer(interval);

        do
        {
            try
            {
                await ProcessDueFollowUpsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Follow-up reminder poll failed; will retry next tick");
            }
        }
        while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>
    /// One tick: enumerate the organizations with something due, then process each in its own scope.
    /// A scope is never reused across organizations — <c>TenantContext</c> refuses to be re-pointed
    /// at a second one, which is the guard that turns "the loop forgot to reset the tenant" from a
    /// silent cross-tenant publish into an exception. One organization's failure is logged and the
    /// loop continues, since isolating failures per organization is the whole reason the loop exists.
    /// </summary>
    internal async Task<int> ProcessDueFollowUpsAsync(CancellationToken cancellationToken)
    {
        var organizationIds = await EnumerateOrganizationsWithDueFollowUpsAsync(cancellationToken);
        if (organizationIds.Count == 0)
        {
            return 0;
        }

        var publishedCount = 0;
        foreach (var organizationId in organizationIds)
        {
            using var scope = scopeFactory.CreateScope();
            scope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(organizationId);

            var reminderService = scope.ServiceProvider.GetRequiredService<IFollowUpReminderService>();

            try
            {
                publishedCount += await reminderService.ProcessDueFollowUpsAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "Follow-up reminder poll failed for organization {OrganizationId}; other organizations continue",
                    organizationId);
            }
        }

        if (publishedCount > 0)
        {
            logger.LogInformation(
                "Published {Count} due company follow-up reminder(s) across {OrganizationCount} organization(s)",
                publishedCount, organizationIds.Count);
        }

        return publishedCount;
    }

    /// <summary>
    /// Enter system mode before resolving the DbContext so only this read uses PostgresSystem.
    /// No company details cross the system scope boundary.
    /// </summary>
    private async Task<IReadOnlyList<Guid>> EnumerateOrganizationsWithDueFollowUpsAsync(
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;

        using var scope = scopeFactory.CreateScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().EnterSystemMode();

        var databaseContext = scope.ServiceProvider.GetRequiredService<CompanyDbContext>();
        await using var transactionScope = await TenantTransactionScope.BeginReadAsync(databaseContext, cancellationToken);

        return await databaseContext.Companies
            .IgnoreQueryFilters()
            .Where(company => company.OrganizationId != Guid.Empty
                              && company.NextActionAt != null
                              && company.NextActionAt <= now
                              && company.FollowUpNotifiedAt == null
                              && (company.FollowUpClaimUntil == null || company.FollowUpClaimUntil <= now))
            .Select(company => company.OrganizationId)
            .Distinct()
            .ToListAsync(cancellationToken);
    }
}
