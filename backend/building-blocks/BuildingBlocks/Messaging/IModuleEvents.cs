namespace Sellevate.BuildingBlocks.Messaging;

/// <summary>
/// Collects changes for the next SaveChangesAsync in this scope. Required handlers
/// participate in the originating transaction. A failed save discards its changes.
/// </summary>
public interface IModuleEvents
{
    /// <summary>Uses the current tenant unless the caller explicitly supplies an organization.</summary>
    void Raise<T>(string type, T data, Guid? organizationId = null);
}
