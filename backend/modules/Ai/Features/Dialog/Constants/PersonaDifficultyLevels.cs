namespace Sellevate.Ai.Features.Dialog.Constants;

/// <summary>
/// Company call contexts and Learning assignment briefs share these difficulty keys.
/// An unknown spelling falls back to the middle level.
///
/// <para>
/// These are the keys only. <c>CompanyContextPromptBuilder</c> and
/// <c>AssignmentPracticePromptBuilder</c> each keep their own wording for what a level means to the
/// model, deliberately unshared — see the note on
/// <c>AssignmentPracticePromptBuilder.DescribeDifficultyToughness</c>.
/// </para>
/// </summary>
public static class PersonaDifficultyLevels
{
    /// <summary>Friendly, easily engaged.</summary>
    public const string Easy = "Easy";

    /// <summary>Sceptical, demanding, objects actively.</summary>
    public const string Hard = "Hard";
}
