namespace Sellevate.BuildingBlocks.Contracts.Ai;

public sealed record ParsedCallLogDto(string? ContactName, string Subject, string Outcome, DateTime? OccurredAt);
