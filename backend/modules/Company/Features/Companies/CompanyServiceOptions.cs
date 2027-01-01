namespace Sellevate.Company.Features.Companies;

/// <summary>
/// CRM settings bound from the Companies section. The session count limit follows the AI contract.
/// </summary>
public sealed class CompanyServiceOptions
{
    public const string SectionName = "Companies";

    /// <summary>Maximum duration of a metered AI operation, including provider retries.</summary>
    public int AiTimeoutSeconds { get; set; } = 100;

    /// <summary>
    /// How much of a company's description the list view carries. The list is a summary, so this
    /// only bounds the excerpt — the full description is always available on the detail read.
    /// </summary>
    public int DescriptionExcerptLength { get; set; } = 160;

    /// <summary>
    /// How many distinct recent practice goals the goal picker offers, most recently used first.
    /// </summary>
    public int RecentGoalCount { get; set; } = 5;

    /// <summary>
    /// How many of the newest call-log entries are fed to the briefing prompt. Raising it costs
    /// prompt tokens on every briefing generation.
    /// </summary>
    public int RecentCallLogCountForBriefing { get; set; } = 5;

    /// <summary>
    /// How long a "no usable feedback yet" readiness result is trusted before the fan-out over the
    /// company's practice sessions is retried. Short on purpose: feedback can land at any moment,
    /// and the eager invalidation on a new practice call only covers the signal it can see.
    /// </summary>
    public int ReadinessNoFeedbackCacheMinutes { get; set; } = 2;
}
