namespace Sellevate.BuildingBlocks.Contracts.Ai;

public record ExerciseEvaluationResult(
    bool IsCorrect,
    int Score,
    string? Explanation,
    string? AiFeedback,
    /// <summary>
    /// For <c>spot_mistake</c>, AI returns the planted line's index to Learning after grading.
    /// Other exercise types leave it null.
    /// </summary>
    int? CorrectLineIndex = null
);
