namespace Sellevate.BuildingBlocks.Contracts.Ai;

public sealed record BriefingCallLogDto(
    string? ContactName,
    string Subject,
    string Outcome,
    DateTime OccurredAt);
