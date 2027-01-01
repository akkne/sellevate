using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.BuildingBlocks.Messaging;

internal sealed class ModuleEvents(ITenantContext tenant, LocalEventDispatcher dispatcher)
    : IModuleEvents, IEventPublisher
{
    /// <summary>
    /// One scoped service can be shared by multiple DbContexts. Only the owner of the transaction may
    /// finish it. Each nested handler has its own pending events.
    /// </summary>
    private readonly Dictionary<DbContext, ModuleTransaction> _owners = [];
    private readonly List<EventEnvelope> _pending = [];
    private ModuleTransaction? _raisedIn;

    internal ModuleTransaction? Joined { get; set; }

    internal bool HasPending => _pending.Count != 0;

    public void Raise<T>(string type, T data, Guid? organizationId = null)
    {
        ValidateRecipient(type, data, organizationId);
        var current = ActiveTransaction();
        DiscardAbandonedEvents(current);
        _raisedIn = current;
        _pending.Add(EventEnvelope.Create(type, data, organizationId: organizationId ?? tenant.OrganizationId));
    }

    public Task PublishAsync<TData>(
        string eventType,
        TData data,
        int version = 1,
        Guid? organizationId = null,
        CancellationToken cancellationToken = default)
    {
        ValidateRecipient(eventType, data, organizationId);
        var envelope = EventEnvelope.Create(eventType, data, version, organizationId);
        return dispatcher.PublishAsync(envelope, tenant, ActiveTransaction(), cancellationToken);
    }

    /// <summary>
    /// Validate before choosing direct, transactional or after-commit dispatch. An ordinary notification
    /// must never escape its tenant just because it has no SQL subscribers.
    /// </summary>
    private void ValidateRecipient<T>(string type, T data, Guid? organizationId)
    {
        if (tenant.OrganizationId is not { } caller || organizationId is not { } destination || caller == destination)
        {
            return;
        }

        if (type is Topics.ChatMessageSent or Topics.ChatMessageRead or Topics.FriendRequestReceived or Topics.FriendRequestAccepted
            && data is IPersonalNotification notification && notification.RecipientId == destination)
        {
            return;
        }

        throw new InvalidOperationException("The event organization differs from the caller's organization.");
    }

    internal void Started(DbContext context, DbTransaction transaction)
    {
        var owner = new ModuleTransaction(transaction, tenant.OrganizationId, tenant.IsPlatformWide, tenant.IsSystem);
        _owners[context] = owner;
        if (HasPending)
        {
            _raisedIn ??= owner;
        }
    }

    internal ModuleTransaction? Find(DbTransaction transaction)
        => Joined?.Transaction == transaction
            ? Joined
            : _owners.Values.SingleOrDefault(owner => owner.Transaction == transaction);

    internal ModuleTransaction? Finish(DbContext? context, DbTransaction transaction)
    {
        if (context is null || !_owners.TryGetValue(context, out var owner) || owner.Transaction != transaction)
        {
            return null;
        }

        _owners.Remove(context);
        if (_raisedIn == owner)
        {
            ClearPending();
        }

        return owner;
    }

    internal EventEnvelope[] TakePending(DbContext context)
    {
        if (!HasPending)
        {
            return [];
        }

        DiscardAbandonedEvents(ActiveTransaction());
        if (_raisedIn is not null && context.Database.CurrentTransaction?.GetDbTransaction() != _raisedIn.Transaction)
        {
            throw new InvalidOperationException("SaveChangesAsync must use the transaction in which the events were raised.");
        }

        var batch = _pending.ToArray();
        ClearPending();
        return batch;
    }

    internal void EnsureCanCommit(ModuleTransaction transaction)
    {
        if (Joined == transaction)
        {
            throw new InvalidOperationException("Only the originating scope can commit a shared transaction.");
        }

        transaction.EnsureValid();
        if (HasPending && _raisedIn == transaction)
        {
            throw new InvalidOperationException("Call SaveChangesAsync for raised events before committing.");
        }
    }

    private void ClearPending()
    {
        _pending.Clear();
        _raisedIn = null;
    }

    /// <summary>
    /// Cleans up transactions disposed without an explicit rollback, which do not trigger EF callbacks.
    /// </summary>
    private void DiscardAbandonedEvents(ModuleTransaction? current)
    {
        if (_raisedIn is not null && _raisedIn != current)
        {
            ClearPending();
        }
    }

    internal ModuleTransaction? ActiveTransaction()
    {
        if (Joined is not null)
        {
            return Joined;
        }

        ModuleTransaction? active = null;
        foreach (var (context, owner) in _owners)
        {
            if (!IsCurrent(context, owner.Transaction))
            {
                _owners.Remove(context);
                continue;
            }

            active = active is null
                ? owner
                : throw new InvalidOperationException("Multiple independent transactions are active in one module event scope.");
        }

        return active;
    }

    /// <summary>Disposing the owner itself can also roll back its transaction without notifying EF.</summary>
    private static bool IsCurrent(DbContext context, DbTransaction transaction)
    {
        try
        {
            return context.Database.CurrentTransaction?.GetDbTransaction() == transaction;
        }
        catch (ObjectDisposedException)
        {
            return false;
        }
    }
}
