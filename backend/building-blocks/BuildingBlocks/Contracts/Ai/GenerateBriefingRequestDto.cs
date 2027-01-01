namespace Sellevate.BuildingBlocks.Contracts.Ai;

public sealed record GenerateBriefingRequestDto(
    string CompanyDescription,
    string? Goal,
    List<BriefingCallLogDto> RecentCalls,
    List<string> FeedbackSummaries);
