namespace Sellevate.BuildingBlocks.Messaging;

/// <summary>Invokes local subscribers in order. Use IModuleEvents for events raised before a database save.</summary>
public interface IEventPublisher
{
    /// <summary>
    /// Publishes an event immediately, joining the caller's active SQL transaction if present.
    /// The event type selects subscribers and is carried in the envelope.
    /// Supply the organization explicitly for tenant events.
    /// </summary>
    Task PublishAsync<TData>(
        string eventType,
        TData data,
        int version = 1,
        Guid? organizationId = null,
        CancellationToken cancellationToken = default);
}
