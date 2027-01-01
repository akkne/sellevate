using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Sellevate.BuildingBlocks.Eventing;

namespace Sellevate.BuildingBlocks.Messaging;

/// <summary>
/// Keeps the originating save and all required module writes atomic. An existing explicit
/// transaction remains owned by its caller. Otherwise the interceptor owns only this save.
/// </summary>
internal sealed class ModuleEventInterceptor(ModuleEvents events, LocalEventDispatcher dispatcher)
    : SaveChangesInterceptor, IDbTransactionInterceptor
{
    private sealed record Batch(EventEnvelope[] Events, IDbContextTransaction? Owned);

    private readonly Dictionary<DbContext, Batch> _batches = [];

    /// <summary>
    /// EF does not fire SaveChangesFailed if another SavingChanges interceptor vetoes the operation.
    /// Capture before tenant validation, then open a transaction only after it passes.
    /// </summary>
    internal sealed class EventCapture(ModuleEvents events) : SaveChangesInterceptor
    {
        private readonly Dictionary<DbContext, EventEnvelope[]> _captured = [];

        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
            => events.HasPending
                ? throw new InvalidOperationException("Use SaveChangesAsync to dispatch module events.")
                : result;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context is { } context)
            {
                _captured.Remove(context);
                if (events.HasPending)
                {
                    _captured[context] = events.TakePending(context);
                }
            }

            return ValueTask.FromResult(result);
        }

        internal EventEnvelope[] Take(DbContext context)
            => _captured.Remove(context, out var events) ? events : [];
    }

    internal EventCapture Capture { get; } = new(events);

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not { } context)
        {
            return result;
        }

        var pending = Capture.Take(context);
        if (pending.Length == 0 || result.HasResult)
        {
            return result;
        }

        var owned = context.Database.IsRelational() && context.Database.CurrentTransaction is null
            ? await context.Database.BeginTransactionAsync(cancellationToken)
            : null;
        _batches.Add(context, new Batch(pending, owned));
        return result;
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not { } context || !_batches.Remove(context, out var batch))
        {
            return result;
        }

        await using var owned = batch.Owned;
        ModuleTransaction? transaction = null;
        if (context.Database.IsRelational())
        {
            var current = context.Database.CurrentTransaction
                ?? throw new InvalidOperationException("The originating transaction ended before dispatch.");
            transaction = events.Find(current.GetDbTransaction())
                ?? throw new InvalidOperationException("Module events require a transaction owned by the module runtime.");
        }

        foreach (var envelope in batch.Events)
        {
            await dispatcher.DispatchAsync(envelope, transaction, cancellationToken);
        }

        if (owned is not null)
        {
            await owned.CommitAsync(cancellationToken);
        }

        return result;
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
        => DiscardAsync(eventData.Context);

    public override Task SaveChangesCanceledAsync(DbContextEventData eventData, CancellationToken cancellationToken = default)
        => DiscardAsync(eventData.Context);

    public override async ValueTask<InterceptionResult> ThrowingConcurrencyExceptionAsync(
        ConcurrencyExceptionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
    {
        await DiscardAsync(eventData.Context);
        return result;
    }

    private async Task DiscardAsync(DbContext? context)
    {
        if (context is not null && _batches.Remove(context, out var batch) && batch.Owned is not null)
        {
            await batch.Owned.DisposeAsync();
        }
    }

    public DbTransaction TransactionStarted(DbConnection connection, TransactionEndEventData eventData, DbTransaction result)
    {
        if (eventData.Context is { } context)
        {
            events.Started(context, result);
        }

        return result;
    }

    public ValueTask<DbTransaction> TransactionStartedAsync(
        DbConnection connection, TransactionEndEventData eventData, DbTransaction result,
        CancellationToken cancellationToken = default)
        => ValueTask.FromResult(TransactionStarted(connection, eventData, result));

    public InterceptionResult TransactionCommitting(
        DbTransaction transaction, TransactionEventData eventData, InterceptionResult result)
    {
        if (events.Find(transaction) is { } owner)
        {
            events.EnsureCanCommit(owner);
            if (owner.Effects.Count > 0)
            {
                throw new InvalidOperationException("Use CommitAsync to complete module events.");
            }
        }

        return result;
    }

    public ValueTask<InterceptionResult> TransactionCommittingAsync(
        DbTransaction transaction, TransactionEventData eventData, InterceptionResult result,
        CancellationToken cancellationToken = default)
    {
        if (events.Find(transaction) is { } owner)
        {
            events.EnsureCanCommit(owner);
        }

        return ValueTask.FromResult(result);
    }

    public void TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData)
        => events.Finish(eventData.Context, transaction);

    public Task TransactionCommittedAsync(
        DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        var owner = events.Finish(eventData.Context, transaction);
        if (owner is null || owner.Effects.Count == 0)
        {
            return Task.CompletedTask;
        }

        if (eventData.Context?.Database.CurrentTransaction is ModuleRelationalTransaction current)
        {
            current.AfterCommit = () => dispatcher.AfterCommitAsync(owner);
            return Task.CompletedTask;
        }

        return dispatcher.AfterCommitAsync(owner);
    }

    public void TransactionRolledBack(DbTransaction transaction, TransactionEndEventData eventData)
        => events.Finish(eventData.Context, transaction)?.Abort();

    public Task TransactionRolledBackAsync(
        DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        TransactionRolledBack(transaction, eventData);
        return Task.CompletedTask;
    }

    public void TransactionFailed(DbTransaction transaction, TransactionErrorEventData eventData)
        => events.Find(transaction)?.Abort();

    public Task TransactionFailedAsync(
        DbTransaction transaction, TransactionErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        TransactionFailed(transaction, eventData);
        return Task.CompletedTask;
    }
}
