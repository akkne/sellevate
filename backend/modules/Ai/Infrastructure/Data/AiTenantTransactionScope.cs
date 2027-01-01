using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Sellevate.Ai.Infrastructure.Data;

/// <summary>
/// <c>TenantConnectionInterceptor</c> sets the current organization with
/// <c>SET LOCAL</c>. Even a read needs a transaction to see the organization's
/// prompt overrides. Nested scopes reuse the active transaction. Only the owner
/// can commit it, and an uncommitted read scope rolls back on disposal.
/// </summary>
internal sealed class AiTenantTransactionScope : IAsyncDisposable
{
    private readonly IDbContextTransaction? _ownedTransaction;
    private bool _committed;

    private AiTenantTransactionScope(IDbContextTransaction? ownedTransaction) => _ownedTransaction = ownedTransaction;

    public static Task<AiTenantTransactionScope> BeginReadAsync(
        AiDbContext databaseContext,
        CancellationToken cancellationToken)
        => BeginAsync(databaseContext, cancellationToken);

    public static Task<AiTenantTransactionScope> BeginWriteAsync(
        AiDbContext databaseContext,
        CancellationToken cancellationToken)
        => BeginAsync(databaseContext, cancellationToken);

    /// <summary>
    /// Opens a transaction, or hands back an inert scope. Inert in two cases: a transaction is already
    /// open (the outermost scope owns the commit), or the provider is not relational — which is true
    /// only for the in-memory provider the unit tests use, and that has neither transactions nor
    /// row-level security.
    /// </summary>
    private static async Task<AiTenantTransactionScope> BeginAsync(
        AiDbContext databaseContext,
        CancellationToken cancellationToken)
    {
        if (!databaseContext.Database.IsRelational() || databaseContext.Database.CurrentTransaction is not null)
        {
            return new AiTenantTransactionScope(null);
        }

        return new AiTenantTransactionScope(await databaseContext.Database.BeginTransactionAsync(cancellationToken));
    }

    public async Task CommitAsync(CancellationToken cancellationToken)
    {
        if (_ownedTransaction is null)
        {
            return;
        }

        await _ownedTransaction.CommitAsync(cancellationToken);
        _committed = true;
    }

    public async ValueTask DisposeAsync()
    {
        if (_ownedTransaction is null)
        {
            return;
        }

        if (!_committed)
        {
            await _ownedTransaction.RollbackAsync();
        }

        await _ownedTransaction.DisposeAsync();
    }
}
