namespace Sellevate.Ai.Features.Dialog.Constants;

/// <summary>
/// AI shows a 0–10 grade to the learner. Before publishing <c>DialogEvaluated</c>,
/// it scales the grade to 0–100 with <see cref="LearningServiceScaleFactor"/> so
/// Learning can compare it directly with assignment thresholds.
/// </summary>
public static class DialogScoreScale
{
    /// <summary>Lowest grade. A conversation the manager wrecked.</summary>
    public const int Minimum = 0;

    /// <summary>Highest grade the model is asked for and the learner is shown.</summary>
    public const int Maximum = 10;

    /// <summary>Converts a 0–10 dialog grade to Learning's 0–100 scale.</summary>
    public const int LearningServiceScaleFactor = 10;
}
