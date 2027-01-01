using Sellevate.Ai.Features.Dialog.Coaching;

namespace Sellevate.Ai.Features.Dialog.Models;

public sealed class DialogFeedbackDto
{
    public string Summary { get; set; } = null!;
    public string Content { get; set; } = null!;
    public int Score { get; set; }

    /// <summary>False when grading failed, true even for an explicit zero, null for older records.</summary>
    public bool? ScoreConfirmed { get; set; }

    public string? ScoreNote { get; set; }

    public DateTime GeneratedAt { get; set; }

    public CoachingPoint[] Evidence { get; set; } = [];

    public TrainingPlanStep[] TrainingPlan { get; set; } = [];

    public static DialogFeedbackDto FromEntity(DialogFeedback feedback) => new()
    {
        Summary = feedback.Summary,
        Content = feedback.Content,
        Score = feedback.Score,
        ScoreConfirmed = feedback.ScoreConfirmed,
        ScoreNote = feedback.ScoreNote,
        Evidence = feedback.Evidence,
        TrainingPlan = feedback.TrainingPlan,
        GeneratedAt = feedback.GeneratedAt
    };
}
