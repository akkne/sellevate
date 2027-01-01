namespace Sellevate.Analytics.Features.Funnels.Constants;

/// <summary>Bounded labels shared by the assignment progress counters. Unknown statuses are ignored.</summary>
public static class AssignmentProgressStatuses
{
    public const string NotStarted = "not_started";
    public const string InProgress = "in_progress";
    public const string Completed = "completed";
    public const string FailedThreshold = "failed_threshold";

    public static readonly IReadOnlySet<string> Known = new HashSet<string>(StringComparer.Ordinal)
    {
        NotStarted,
        InProgress,
        Completed,
        FailedThreshold,
    };
}
