using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.BuildingBlocks.Messaging;

/// <summary>Materialize a module read inside the caller's transaction when one is active.</summary>
public interface IModuleQueries<TContext> where TContext : DbContext, IModuleDbContext
{
    Task<TResult> ReadAsync<TResult>(Func<TContext, Task<TResult>> read, CancellationToken cancellationToken);
}

internal sealed class ModuleQueries<TContext>(
    TContext context, ITenantContext tenant, ModuleEvents events, IServiceScopeFactory scopes)
    : IModuleQueries<TContext> where TContext : DbContext, IModuleDbContext
{
    /// <summary>
    /// The caller's scoped context remains independent. AddModuleDbContext attaches a
    /// temporary reader without changing SQL session settings or granting it a commit.
    /// </summary>
    public async Task<TResult> ReadAsync<TResult>(Func<TContext, Task<TResult>> read, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var owner = events.ActiveTransaction();
        if (owner is null)
        {
            if (context.Database.IsRelational() && context.Database.CurrentTransaction is not null)
            {
                throw new InvalidOperationException("The read context is attached to a transaction outside this scope.");
            }

            return await read(context);
        }

        owner.EnsureValid();
        if (owner.OrganizationId != tenant.OrganizationId || owner.PlatformMode != tenant.IsPlatformWide
            || owner.SystemMode != tenant.IsSystem)
        {
            throw new InvalidOperationException("The read scope differs from the transaction's tenant or role.");
        }

        if (context.Database.CurrentTransaction is { } current)
        {
            if (current.GetDbTransaction() != owner.Transaction)
            {
                throw new InvalidOperationException("The module already participates in another transaction.");
            }

            return await read(context);
        }

        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var reader = services.GetRequiredService<TenantContext>();
        if (tenant.IsSystem)
        {
            reader.EnterSystemMode();
        }

        if (tenant.OrganizationId is { } id)
        {
            reader.SetOrganization(id);
        }

        if (tenant.IsPlatformWide)
        {
            reader.EnterPlatformMode();
        }

        services.GetRequiredService<ModuleEvents>().Joined = owner;
        var borrowed = services.GetRequiredService<TContext>();
        if (borrowed.Database.CurrentTransaction?.GetDbTransaction() != owner.Transaction)
        {
            throw new InvalidOperationException("The module read must use the originating transaction.");
        }

        borrowed.ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking;
        return await read(borrowed);
    }
}
