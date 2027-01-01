using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;

namespace Sellevate.BuildingBlocks.Messaging;

/// <summary>
/// EF reports TransactionCommitted before releasing its connection. Run confirmed effects
/// after the normal EF cleanup so subscribers can use the same bounded connection pool.
/// </summary>
internal sealed class ModuleTransactionFactory(RelationalTransactionFactoryDependencies dependencies)
    : RelationalTransactionFactory(dependencies)
{
    public override RelationalTransaction Create(
        IRelationalConnection connection, DbTransaction transaction, Guid transactionId,
        IDiagnosticsLogger<DbLoggerCategory.Database.Transaction> logger, bool transactionOwned)
        => new ModuleRelationalTransaction(connection, transaction, transactionId, logger, transactionOwned,
            Dependencies.SqlGenerationHelper);
}

/// <summary>
/// Only a confirmed database commit arms the callback. Let EF release its reference to
/// the connection. A manually opened connection remains under its caller's control.
/// </summary>
internal sealed class ModuleRelationalTransaction(
    IRelationalConnection connection, DbTransaction transaction, Guid transactionId,
    IDiagnosticsLogger<DbLoggerCategory.Database.Transaction> logger, bool transactionOwned,
    ISqlGenerationHelper sqlGenerationHelper)
    : RelationalTransaction(connection, transaction, transactionId, logger, transactionOwned, sqlGenerationHelper)
{
    internal Func<Task>? AfterCommit { private get; set; }

    public override async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await base.CommitAsync(cancellationToken);
        }
        finally
        {
            if (AfterCommit is { } callback)
            {
                AfterCommit = null;
                await callback();
            }
        }
    }
}
