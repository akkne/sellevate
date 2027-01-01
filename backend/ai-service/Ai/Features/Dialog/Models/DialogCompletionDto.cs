using Sellevate.Ai.Features.Dialog.Coaching;

namespace Sellevate.Ai.Features.Dialog.Models;

/// <summary>Same public feedback as in a saved conversation, plus the experience earned.</summary>
public sealed record DialogCompletionDto(
    string Summary,
    string Content,
    int Score,
    bool? ScoreConfirmed,
    string? ScoreNote,
    DateTime GeneratedAt,
    CoachingPoint[] Evidence,
    TrainingPlanStep[] TrainingPlan,
    int XpEarned)
{
    public static DialogCompletionDto FromResult(DialogFeedbackResult result)
    {
        var feedback = result.Feedback;
        return new DialogCompletionDto(feedback.Summary, feedback.Content, feedback.Score, feedback.ScoreConfirmed,
            feedback.ScoreNote, feedback.GeneratedAt, feedback.Evidence, feedback.TrainingPlan, result.XpEarned);
    }
}
