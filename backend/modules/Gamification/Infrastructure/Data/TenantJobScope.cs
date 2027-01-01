using Microsoft.EntityFrameworkCore;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Gamification.Infrastructure.Data;

/// <summary>
/// Enumerate distinct organizations with the system job connection, then run each unit of
/// work on the normal application connection with a fresh organization-scoped context.
/// </summary>
internal static class TenantJobScope
{
    /// <summary>
    /// The distinct organizations that own a row in <paramref name="selectOrganizationIds"/>.
    /// Selects a single column — organization ids — and never reads row content.
    /// </summary>
    internal static async Task<IReadOnlyList<Guid>> EnumerateOrganizationsAsync(
        IServiceScopeFactory scopeFactory,
        Func<GamificationDbContext, IQueryable<Guid>> selectOrganizationIds,
        CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().EnterSystemMode();

        var databaseContext = scope.ServiceProvider.GetRequiredService<GamificationDbContext>();

        return await selectOrganizationIds(databaseContext)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// A fresh scope with <paramref name="organizationId"/> set on it. One scope per organization,
    /// never one reused across them: <see cref="TenantContext"/> refuses to be re-pointed at a
    /// second organization, which is the guard that turns "the loop forgot to reset the tenant"
    /// from a silent cross-tenant write into an exception.
    /// </summary>
    internal static IServiceScope ForOrganization(IServiceScopeFactory scopeFactory, Guid organizationId)
    {
        var scope = scopeFactory.CreateScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(organizationId);
        return scope;
    }
}
