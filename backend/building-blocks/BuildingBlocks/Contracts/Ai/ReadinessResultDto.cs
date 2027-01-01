namespace Sellevate.BuildingBlocks.Contracts.Ai;

public sealed record ReadinessResultDto(
    int Score,
    List<string> Strengths,
    List<string> Gaps,
    string Recommendation);
