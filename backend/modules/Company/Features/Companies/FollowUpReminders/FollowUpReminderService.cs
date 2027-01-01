using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Company.Eventing;
using Sellevate.Company.Infrastructure.Data;

namespace Sellevate.Company.Features.Companies.FollowUpReminders;

/// <summary>
/// A short lease on the original follow-up survives worker crashes. Delivery happens outside SQL.
/// Only Notification's acknowledgement marks this due date as delivered. Redis deduplicates replay
/// by company and due date if the process exits between delivery and acknowledgement.
/// </summary>
internal sealed class FollowUpReminderService(
    CompanyDbContext databaseContext,
    ITenantContext tenantContext,
    IEventPublisher eventPublisher,
    IOptions<FollowUpReminderOptions> options,
    ILogger<FollowUpReminderService> logger) : IFollowUpReminderService
{
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(5);

    public async Task<int> ProcessDueFollowUpsAsync(CancellationToken cancellationToken = default)
    {
        if (tenantContext.IsSystem || tenantContext.IsPlatformWide)
        {
            throw new InvalidOperationException(
                "FollowUpReminderService must run for one organization, never in system mode or platform mode.");
        }

        var organizationId = tenantContext.OrganizationId
            ?? throw new InvalidOperationException("FollowUpReminderService requires an organization.");
        if (databaseContext.Database.CurrentTransaction is not null)
        {
            throw new InvalidOperationException("Reminder delivery requires its own transaction boundary.");
        }

        var now = DateTime.UtcNow;
        List<Guid> ids;
        await using (var read = await TenantTransactionScope.BeginReadAsync(databaseContext, cancellationToken))
        {
            ids = await databaseContext.Companies
                .Where(company => company.NextActionAt <= now && company.FollowUpNotifiedAt == null
                    && (company.FollowUpClaimUntil == null || company.FollowUpClaimUntil <= now))
                .OrderBy(company => company.NextActionAt)
                .ThenBy(company => company.Id)
                .Select(company => company.Id)
                .Take(Math.Max(1, options.Value.BatchSize))
                .ToListAsync(cancellationToken);
        }

        var delivered = 0;
        foreach (var id in ids)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var claimId = Guid.NewGuid();
            var reminder = await TryClaimAsync(id, organizationId, claimId, cancellationToken);
            if (reminder is null)
            {
                continue;
            }

            var accepted = await DeliverAsync(reminder, organizationId, cancellationToken);
            if (await CompleteAsync(reminder, organizationId, claimId, accepted, cancellationToken))
            {
                delivered++;
            }
        }

        return delivered;
    }

    /// <summary>
    /// A reschedule or another claimant may change the row during the external call.
    /// </summary>
    private async Task<CompanyFollowUpDueEvent?> TryClaimAsync(
        Guid companyId, Guid organizationId, Guid claimId, CancellationToken cancellationToken)
    {
        await using var scope = await TenantTransactionScope.BeginWriteAsync(databaseContext, cancellationToken);
        var company = await databaseContext.TryLockReminderAsync(companyId, organizationId, cancellationToken);
        var now = DateTime.UtcNow;
        if (company?.NextActionAt is not { } dueAt || dueAt > now ||
            company.FollowUpNotifiedAt is not null || company.FollowUpClaimUntil > now)
        {
            return null;
        }

        company.FollowUpClaimId = claimId;
        company.FollowUpClaimUntil = now.Add(LeaseDuration);
        await databaseContext.SaveChangesAsync(cancellationToken);
        await scope.CommitAsync(cancellationToken);

        databaseContext.Entry(company).State = EntityState.Detached;
        return new CompanyFollowUpDueEvent(company.Id, company.UserId, company.Name, dueAt, company.NextActionNote);
    }

    private async Task<bool> CompleteAsync(
        CompanyFollowUpDueEvent reminder, Guid organizationId, Guid claimId, bool accepted,
        CancellationToken cancellationToken)
    {
        await using var scope = await TenantTransactionScope.BeginWriteAsync(databaseContext, cancellationToken);
        var company = await databaseContext.TryLockReminderAsync(reminder.CompanyId, organizationId, cancellationToken);
        if (company?.FollowUpClaimId != claimId || company.NextActionAt != reminder.NextActionAt)
        {
            return false;
        }

        company.ReleaseFollowUpClaim();
        if (accepted)
        {
            company.FollowUpNotifiedAt = DateTime.UtcNow;
        }

        await databaseContext.SaveChangesAsync(cancellationToken);
        await scope.CommitAsync(cancellationToken);
        databaseContext.Entry(company).State = EntityState.Detached;
        return accepted;
    }

    private async Task<bool> DeliverAsync(
        CompanyFollowUpDueEvent payload, Guid organizationId, CancellationToken cancellationToken)
    {
        var attempts = Math.Clamp(options.Value.PublishMaxAttempts, 1, 10);
        var delay = Math.Clamp(options.Value.PublishRetryBaseDelayMilliseconds, 0, 1000);
        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                await eventPublisher.PublishAsync(
                    Topics.CompanyFollowUpDue,
                    payload,
                    organizationId: organizationId,
                    cancellationToken: cancellationToken);
                return true;
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                if (attempt == attempts)
                {
                    logger.LogError(exception,
                        "Reminder for company {CompanyId} was not confirmed. Retrying next tick", payload.CompanyId);
                    break;
                }

                logger.LogWarning("Retrying reminder for company {CompanyId} after attempt {Attempt}",
                    payload.CompanyId, attempt);
                await Task.Delay(TimeSpan.FromMilliseconds(delay * attempt), cancellationToken);
            }
        }

        return false;
    }
}
