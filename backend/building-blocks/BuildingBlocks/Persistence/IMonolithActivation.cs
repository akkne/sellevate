namespace Sellevate.BuildingBlocks.Persistence;

/// <summary>
/// UTC time recorded once when adopting the new schema. Reconciliation may replay only
/// domain activity at or after this boundary, never notifications from the previous installation.
/// </summary>
public interface IMonolithActivation
{
    DateTime SinceUtc { get; }
}
