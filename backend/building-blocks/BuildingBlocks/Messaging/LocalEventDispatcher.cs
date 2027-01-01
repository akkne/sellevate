using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Prometheus;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.BuildingBlocks.Messaging;

internal sealed class LocalEventDispatcher(
    IEnumerable<LocalEventHandler> handlers,
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    ILogger<LocalEventDispatcher> logger)
{
    private static readonly Counter Deliveries = Metrics.CreateCounter(
        "sellevate_module_events_total", "Local event handler invocations grouped by phase and outcome.",
        new CounterConfiguration { LabelNames = ["handler", "event_type", "phase", "result"] });

    private readonly ILookup<string, LocalEventHandler> _handlers = handlers
        .SelectMany(handler => handler.Subscriptions.Distinct().Select(type => (type, handler)))
        .ToLookup(item => item.type, item => item.handler, StringComparer.Ordinal);

    /// <summary>
    /// A non-SQL origin (e.g. a MongoDB dialog) still needs one atomic SQL transaction across every
    /// subscriber and its nested events.
    /// </summary>
    internal async Task PublishAsync(
        EventEnvelope envelope, ITenantContext tenant, ModuleTransaction? current, CancellationToken cancellationToken)
    {
        if (current is not null || !_handlers[envelope.Type].Any(handler => !handler.IsAfterCommit))
        {
            await DispatchAsync(envelope, current, cancellationToken);
            return;
        }

        var committed = await CommitAsync(envelope, tenant, cancellationToken);
        await AfterCommitAsync(committed);
    }

    /// <summary>Release the connection before callbacks that may need the same pool.</summary>
    private async Task<ModuleTransaction> CommitAsync(
        EventEnvelope envelope, ITenantContext tenant, CancellationToken cancellationToken)
    {
        var organizationId = envelope.OrganizationId ?? tenant.OrganizationId;
        if (tenant.OrganizationId is { } caller && organizationId != caller)
        {
            throw new InvalidOperationException("The event organization differs from the caller's organization.");
        }

        var connectionString = PostgresConnectionStrings.Workload(configuration, tenant.IsSystem);
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var currentTenant = new TenantContext();
        if (organizationId is { } id)
        {
            currentTenant.SetOrganization(id);
        }

        if (tenant.IsPlatformWide)
        {
            currentTenant.EnterPlatformMode();
        }

        if (new TenantConnectionInterceptor(currentTenant).BuildSetLocalCommandText() is { } sql)
        {
            await using var command = new NpgsqlCommand(sql, connection, transaction);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        var owner = new ModuleTransaction(transaction, organizationId, tenant.IsPlatformWide, tenant.IsSystem);
        await DispatchAsync(envelope, owner, cancellationToken);
        owner.EnsureValid();
        await transaction.CommitAsync(cancellationToken);
        return owner;
    }

    /// <summary>
    /// Invokes SQL handlers sequentially on one connection. Direct non-SQL deliveries report failures to
    /// the caller.
    /// </summary>
    internal async Task DispatchAsync(
        EventEnvelope envelope, ModuleTransaction? transaction, CancellationToken cancellationToken)
    {
        try
        {
            transaction?.EnsureValid();
            cancellationToken.ThrowIfCancellationRequested();
            var subscriptions = _handlers[envelope.Type];
            foreach (var handler in subscriptions)
            {
                handler.Validate(envelope);
            }

            foreach (var handler in subscriptions.Where(handler => !handler.IsAfterCommit))
            {
                if (envelope.OrganizationId is { } id && transaction is not null && transaction.OrganizationId != id)
                {
                    throw new InvalidOperationException("The event organization differs from the active transaction.");
                }

                await InvokeAsync(handler, envelope, transaction, cancellationToken);
            }

            if (transaction is not null)
            {
                if (subscriptions.Any(handler => handler.IsAfterCommit))
                {
                    transaction.Effects.Add(envelope);
                }
            }
            else
            {
                foreach (var handler in subscriptions.Where(handler => handler.IsAfterCommit))
                {
                    await InvokeAsync(handler, envelope, null, cancellationToken);
                }
            }
        }
        catch
        {
            transaction?.Abort();
            throw;
        }
    }

    /// <summary>
    /// A disconnected caller cannot cancel work already committed. Reporting a rollback here would invite
    /// unsafe retries of the originating command.
    /// </summary>
    internal async Task AfterCommitAsync(ModuleTransaction committed)
    {
        foreach (var envelope in committed.Effects)
        {
            foreach (var handler in _handlers[envelope.Type].Where(handler => handler.IsAfterCommit))
            {
                try
                {
                    await InvokeAsync(handler, envelope, null, CancellationToken.None);
                }
                catch (Exception exception)
                {
                    logger.LogError(exception,
                        "Post-commit handler {Handler} failed for {EventType} ({EventId})",
                        handler.GetType().Name, envelope.Type, envelope.EventId);
                }
            }
        }

        committed.Effects.Clear();
    }

    private async Task InvokeAsync(
        LocalEventHandler handler, EventEnvelope envelope, ModuleTransaction? transaction, CancellationToken cancellationToken)
    {
        var result = "failure";
        try
        {
            await InvokeInScopeAsync(handler, envelope, transaction, cancellationToken);
            result = "success";
        }
        finally
        {
            var type = handler.GetType();
            Deliveries.WithLabels(type.FullName ?? type.Name, envelope.Type,
                handler.IsAfterCommit ? "after_commit" : "transactional", result).Inc();
        }
    }

    private async Task InvokeInScopeAsync(
        LocalEventHandler handler, EventEnvelope envelope, ModuleTransaction? transaction, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var tenant = services.GetRequiredService<TenantContext>();
        handler.BindTenant(tenant, envelope);
        if (transaction is { PlatformMode: true } && !tenant.IsSystem)
        {
            tenant.EnterPlatformMode();
        }

        var events = services.GetRequiredService<ModuleEvents>();
        events.Joined = transaction;
        await handler.InvokeAsync(envelope, services, cancellationToken);
        if (events.HasPending)
        {
            throw new InvalidOperationException($"{handler.GetType().Name} raised events without calling SaveChangesAsync.");
        }
    }
}
