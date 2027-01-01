using Sellevate.BuildingBlocks.Eventing;

namespace Sellevate.Analytics.Features.Funnels.Services.Abstract;

public interface IFunnelEventRecorder
{
    /// <summary>Returns false for unknown, invalid or previously counted operations.</summary>
    Task<bool> RecordAsync(EventEnvelope envelope, CancellationToken cancellationToken = default);
}
