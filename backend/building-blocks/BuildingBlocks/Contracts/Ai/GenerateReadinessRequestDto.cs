namespace Sellevate.BuildingBlocks.Contracts.Ai;

public sealed record GenerateReadinessRequestDto(Guid UserId, string? Goal, List<string> SessionIds);
