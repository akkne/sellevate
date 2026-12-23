using Sellevate.Ai.Features.Dialog.Coaching;

namespace Sellevate.Ai.Features.Dialog.Models;

public sealed class FeedbackResult
{
    public string Summary { get; set; } = null!;
    public string TeamSummary { get; set; } = null!;
    public string Content { get; set; } = null!;
    public int XpReward { get; set; }

    /// <summary>A coaching limit still applies after the organization multiplier.</summary>
    internal int? MaximumAwardedXp { get; set; }

    /// <summary>Overall performance grade from 0 to 10 shown to the user in feedback.</summary>
    public int Score { get; set; }

    /// <summary>False when grading failed, true even for an explicit zero, null for older records.</summary>
    public bool? ScoreConfirmed { get; set; }

    public string? ScoreNote { get; set; }

    public CoachingPoint[] Evidence { get; set; } = [];

    public TrainingPlanStep[] TrainingPlan { get; set; } = [];
}
