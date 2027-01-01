using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.BuildingBlocks.Messaging;

/// <summary>
/// A stateless module subscription. Handlers are singletons; mutable dependencies are
/// resolved from a fresh scope with the event's tenant for each invocation.
/// </summary>
public abstract class LocalEventHandler
{
    protected LocalEventHandler(ILogger? logger = null)
    {
        Logger = logger ?? NullLogger.Instance;
    }

    protected ILogger Logger { get; }

    protected abstract IReadOnlyCollection<string> Topics { get; }

    /// <summary>Only explicitly global handlers may process events without an organization.</summary>
    protected virtual bool RequiresOrganization => true;

    /// <summary>External effects run after the transaction containing all required SQL work commits.</summary>
    protected virtual bool AfterCommit => false;

    protected abstract Task HandleAsync(EventEnvelope envelope, IServiceProvider scopedServices, CancellationToken cancellationToken);

    internal IReadOnlyCollection<string> Subscriptions => Topics;

    internal bool IsAfterCommit => AfterCommit;

    internal void BindTenant(TenantContext context, EventEnvelope envelope)
        => ApplyTenantContext(context, envelope, RequiresOrganization, GetType().Name);

    internal void Validate(EventEnvelope envelope)
    {
        if (envelope.OrganizationId == Guid.Empty || (RequiresOrganization && envelope.OrganizationId is null))
        {
            throw new InvalidOperationException($"Organization context is missing for {GetType().Name} ({envelope.Type}).");
        }
    }

    internal Task InvokeAsync(EventEnvelope envelope, IServiceProvider services, CancellationToken cancellationToken)
        => HandleAsync(envelope, services, cancellationToken);

    internal static void ApplyTenantContext(
        TenantContext tenantContext,
        EventEnvelope envelope,
        bool requiresOrganization,
        string consumerName)
    {
        if (envelope.OrganizationId is { } organizationId)
        {
            tenantContext.SetOrganization(organizationId);
        }
        else if (!requiresOrganization)
        {
            tenantContext.EnterSystemMode();
        }
        else
        {
            throw new InvalidOperationException($"Organization context is missing for {consumerName}.");
        }
    }
}
