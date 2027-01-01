namespace Sellevate.Analytics.Features.Tracking.Models;

/// <summary>Frontend action and page from the bounded tracking vocabulary.</summary>
public sealed record TrackEventRequestDto(string Event, string Page);
