namespace Sellevate.BuildingBlocks.Contracts.Ai;

public sealed record GeneratePersonaRequestDto(
    string CompanyDescription,
    string? ContactName,
    string? ContactPosition,
    PersonaDifficulty Difficulty);
