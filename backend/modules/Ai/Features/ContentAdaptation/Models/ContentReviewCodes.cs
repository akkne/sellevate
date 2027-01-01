namespace Sellevate.Ai.Features.ContentAdaptation.Models;

/// <summary>
/// AI accepts only these finding codes from the reviewer. Learning's
/// <c>ContentReviewFindingCodes</c> maps known codes to stable Russian messages
/// and classifies them as blocking or advisory. Stable codes also support comparisons
/// across reviews of the same exercise.
/// </summary>
public static class ContentReviewCodes
{
    /// <summary>More than one answer is defensible.</summary>
    public const string AmbiguousCorrectAnswer = "ambiguous_correct_answer";

    /// <summary>Two options are correct as written, not merely arguable.</summary>
    public const string MultipleCorrectAnswers = "multiple_correct_answers";

    /// <summary>Nobody would ever pick the wrong options.</summary>
    public const string ObviousDistractors = "obvious_distractors";

    /// <summary>The wording of the task contains its own answer.</summary>
    public const string AnswerGivenAway = "answer_given_away";

    /// <summary>Free-answer criteria that cannot be checked — «ответил хорошо».</summary>
    public const string UnmeasurableCriteria = "unmeasurable_criteria";

    /// <summary>The exercise says which answer is right and never says why.</summary>
    public const string MissingExplanation = "missing_explanation";

    /// <summary>The correct answer contains or rewards one of the organization's banned claims.</summary>
    public const string BannedClaimRewarded = "banned_claim_rewarded";

    public static readonly string[] All =
    [
        AmbiguousCorrectAnswer,
        MultipleCorrectAnswers,
        ObviousDistractors,
        AnswerGivenAway,
        UnmeasurableCriteria,
        MissingExplanation,
        BannedClaimRewarded
    ];

    public static bool IsKnown(string? code) => code is not null && All.Contains(code);
}
