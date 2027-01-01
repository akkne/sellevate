namespace Sellevate.Analytics.Infrastructure.Configuration;

/// <summary>Presence window, gauge refresh interval and compaction cadence for the shared API.</summary>
public sealed class PresenceConfiguration
{
    public const string SectionName = "Presence";

    public int WindowMinutes { get; init; } = 5;

    public int GaugeRefreshIntervalSeconds { get; init; } = 20;

    public int PruneIntervalMinutes { get; init; } = 5;
}
