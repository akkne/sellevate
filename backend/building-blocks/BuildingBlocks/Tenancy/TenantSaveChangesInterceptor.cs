using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Sellevate.BuildingBlocks.Tenancy;

/// <summary>
/// Stamps new <see cref="ITenantScoped"/> rows with the current organization when
/// missing and rejects writes to another organization. EF query filters cover reads.
/// Each module registers this guard on its scoped, unpooled context so write violations
/// surface before PostgreSQL evaluates the row-level policy.
/// </summary>
public sealed class TenantSaveChangesInterceptor(ITenantContext tenantContext) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData, InterceptionResult<int> result)
    {
        Enforce(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Enforce(eventData.Context);
        return ValueTask.FromResult(result);
    }

    /// <summary>
    /// Check the organization per <see cref="ITenantScoped"/> entry. Identity can save
    /// global <c>Users</c> and <c>RefreshTokens</c> during login or refresh without
    /// a tenant claim. A write to <c>Invites</c> in the same context still requires a tenant.
    /// </summary>
    private void Enforce(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        if (tenantContext.IsSystem)
        {
            EnforceSystemMode(context);
            return;
        }

        foreach (var entry in context.ChangeTracker.Entries<ITenantScoped>())
        {
            var currentOrganizationId = tenantContext.OrganizationId
                ?? throw new InvalidOperationException("Organization context is not set.");

            switch (entry.State)
            {
                case EntityState.Added:
                    if (entry.Entity.OrganizationId == Guid.Empty)
                    {
                        entry.Entity.OrganizationId = currentOrganizationId;
                    }
                    else if (entry.Entity.OrganizationId != currentOrganizationId)
                    {
                        throw new CrossTenantWriteException(entry.Metadata.Name, currentOrganizationId);
                    }

                    break;

                case EntityState.Modified:
                case EntityState.Deleted:
                    var originalOrganizationId = entry.OriginalValues
                        .GetValue<Guid>(nameof(ITenantScoped.OrganizationId));

                    if (originalOrganizationId != currentOrganizationId
                        || entry.Entity.OrganizationId != originalOrganizationId)
                    {
                        throw new CrossTenantWriteException(entry.Metadata.Name, currentOrganizationId);
                    }

                    break;
            }
        }
    }

    /// <summary>
    /// System mode has no ambient organization to stamp, so it cannot run the checks above — that is
    /// the whole reason it exists. What it must still refuse is the one thing an unset tenant can
    /// silently produce: a brand-new tenant-scoped row carrying the default <c>Guid.Empty</c>, which
    /// belongs to no organization, is visible to none of them, and is unattributable forever after.
    ///
    /// <para>
    /// Background workers can operate across organizations. Each tenant-scoped row must
    /// still name its actual owner even when the worker is in system mode.
    /// </para>
    ///
    /// <para>
    /// A system-mode writer with a genuine organization in hand is unaffected: it sets
    /// <c>OrganizationId</c> on the entity explicitly, which is exactly the auditable act being
    /// asked for.
    /// </para>
    /// </summary>
    private static void EnforceSystemMode(DbContext context)
    {
        foreach (var entry in context.ChangeTracker.Entries<ITenantScoped>())
        {
            if (entry.State == EntityState.Added && entry.Entity.OrganizationId == Guid.Empty)
            {
                throw new InvalidOperationException(
                    $"System mode may not create {entry.Metadata.Name} without an explicit organization.");
            }
        }
    }
}
