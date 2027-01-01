namespace Sellevate.BuildingBlocks.Contracts.Ai;

/// <summary>Metered company operations. The caller verifies ownership before constructing the request.</summary>
public interface ICompanyAi
{
    Task<BriefingResultDto> GenerateBriefingAsync(GenerateBriefingRequestDto request, CancellationToken cancellationToken = default);
    Task<ParsedCallLogDto> ParseLogAsync(ParseCallLogRequestDto request, CancellationToken cancellationToken = default);
    Task<GeneratedPersonaDto> GeneratePersonaAsync(GeneratePersonaRequestDto request, CancellationToken cancellationToken = default);
    Task<ReadinessResultDto?> GenerateReadinessAsync(GenerateReadinessRequestDto request, CancellationToken cancellationToken = default);
}
