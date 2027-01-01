using Sellevate.BuildingBlocks.Contracts.Ai;

namespace Sellevate.Ai.Features.Companies.Services.Abstract;

/// <summary>
/// Scores how ready a seller is for a real call, from the training sessions they have already held. The
/// only service in this feature that reads stored data, and it reads it scoped to the owning user.
/// </summary>
public interface IReadinessService
{
    /// <summary>
    /// Reads only the caller's MongoDB sessions. The model scores sales-call readiness
    /// from available feedback summaries. Company returns HTTP 204 if none are usable.
    /// </summary>
    Task<ReadinessResultDto?> GenerateReadinessAsync(
        GenerateReadinessRequestDto request,
        CancellationToken cancellationToken = default);
}
