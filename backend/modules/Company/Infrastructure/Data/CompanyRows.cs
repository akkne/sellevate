using Microsoft.EntityFrameworkCore;
using CompanyEntity = Sellevate.Company.Features.Companies.Models.Company;

namespace Sellevate.Company.Infrastructure.Data;

internal static class CompanyRows
{
    /// <summary>
    /// Serialize edits affecting a reminder or a readiness cache with the worker's short writes.
    /// Filter the owner before locking. The caller must be in a tenant transaction.
    /// </summary>
    internal static Task<CompanyEntity?> OwnedForUpdateAsync(
        this CompanyDbContext database,
        Guid companyId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        ForgetPreviousRead(database, companyId);
        var query = database.Database.IsRelational()
            ? database.Companies.FromSqlInterpolated($"""
                SELECT * FROM company."Companies"
                WHERE "Id" = {companyId} AND "UserId" = {userId}
                FOR UPDATE
                """)
            : database.Companies.Where(company => company.Id == companyId && company.UserId == userId);

        return query.SingleOrDefaultAsync(cancellationToken);
    }

    /// <summary>Competing workers never wait on rows already locked by another poll or an edit.</summary>
    internal static Task<CompanyEntity?> TryLockReminderAsync(
        this CompanyDbContext database,
        Guid companyId,
        Guid organizationId,
        CancellationToken cancellationToken)
    {
        ForgetPreviousRead(database, companyId);
        var query = database.Database.IsRelational()
            ? database.Companies.FromSqlInterpolated($"""
                SELECT * FROM company."Companies"
                WHERE "Id" = {companyId} AND "OrganizationId" = {organizationId}
                FOR UPDATE SKIP LOCKED
                """)
            : database.Companies.Where(company => company.Id == companyId && company.OrganizationId == organizationId);

        return query.SingleOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// EF otherwise returns the already tracked instance, even after SELECT FOR UPDATE. Another scope may
    /// have claimed, edited or acknowledged this reminder since our read.
    /// </summary>
    private static void ForgetPreviousRead(CompanyDbContext database, Guid companyId)
    {
        if (database.Database.IsRelational() &&
            database.Companies.Local.FindEntry(companyId) is { State: EntityState.Unchanged } previous)
        {
            previous.State = EntityState.Detached;
        }
    }
}
