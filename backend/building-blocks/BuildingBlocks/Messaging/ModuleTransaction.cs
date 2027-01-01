using System.Data.Common;
using Sellevate.BuildingBlocks.Eventing;

namespace Sellevate.BuildingBlocks.Messaging;

/// <summary>
/// Shared only by the owner of a transaction and the handler scopes it explicitly creates.
/// A failed handler vetoes a later commit even if application code caught its exception.
/// </summary>
internal sealed class ModuleTransaction(DbTransaction transaction, Guid? organizationId, bool platformMode, bool systemMode)
{
    internal DbTransaction Transaction { get; } = transaction;

    internal Guid? OrganizationId { get; } = organizationId;

    internal bool PlatformMode { get; } = platformMode;

    internal bool SystemMode { get; } = systemMode;

    internal List<EventEnvelope> Effects { get; } = [];

    internal bool Failed { get; private set; }

    internal void Abort()
    {
        Failed = true;
        Effects.Clear();
    }

    internal void EnsureValid()
    {
        if (Failed)
        {
            throw new InvalidOperationException("A required module handler failed. Roll back this transaction.");
        }
    }
}
