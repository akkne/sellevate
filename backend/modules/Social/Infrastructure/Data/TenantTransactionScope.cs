using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Sellevate.Social.Infrastructure.Data;

/// <summary>
/// Tenant reads and writes require an open transaction for SET LOCAL and RLS.
/// A nested call borrows the active transaction. Only the outermost scope can commit it.
/// </summary>
internal sealed class TenantTransactionScope : IAsyncDisposable
{
    private readonly IDbContextTransaction? _ownedTransaction;
    private bool _committed;

    private TenantTransactionScope(IDbContextTransaction? ownedTransaction) => _ownedTransaction = ownedTransaction;

    public static Task<TenantTransactionScope> BeginReadAsync(
        SocialDbContext databaseContext,
        CancellationToken cancellationToken)
        => BeginAsync(databaseContext, cancellationToken);

    public static Task<TenantTransactionScope> BeginWriteAsync(
        SocialDbContext databaseContext,
        CancellationToken cancellationToken)
        => BeginAsync(databaseContext, cancellationToken);

    /// <summary>
    /// Opens the transaction, unless one is already open or the provider has none. A non-relational
    /// provider is the in-memory one the unit tests use: no transactions and no row-level security, so
    /// there is nothing to scope and the scope becomes an object that owns nothing.
    /// </summary>
    private static async Task<TenantTransactionScope> BeginAsync(
        SocialDbContext databaseContext,
        CancellationToken cancellationToken)
    {
        if (!databaseContext.Database.IsRelational() || databaseContext.Database.CurrentTransaction is not null)
        {
            return new TenantTransactionScope(null);
        }

        return new TenantTransactionScope(await databaseContext.Database.BeginTransactionAsync(cancellationToken));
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
