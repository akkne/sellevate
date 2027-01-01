namespace Sellevate.BuildingBlocks.Contracts.Ai;

/// <summary>
/// AI evaluates the material and extracts its structure in a single model call.
/// Learning can reject the material on the strength of this assessment. A positive verdict
/// still has to pass Learning's structural checks, including objections and script stages.
/// </summary>
/// <param name="IsSufficient">
/// The model's answer to «хватит ли этого на четыре хороших упражнения». False is a refusal it is
/// asked to justify through <paramref name="MissingCodes"/>.
/// </param>
/// <param name="IsOffTopic">
/// The one judgement a character count cannot make: this material is not about selling. Separate from
/// <paramref name="IsSufficient"/> because the answer to it is not «добавьте ещё» — it is «это не тот
/// файл».
/// </param>
/// <param name="MissingCodes">
/// AI keeps only recognized <c>MaterialGapCodes</c> in the result.
/// </param>
/// <param name="Note">
/// Short diagnostic text for operators. Learning displays fixed customer-facing text per code.
/// </param>
public sealed record MaterialSufficiencyDto(
    bool IsSufficient,
    bool IsOffTopic,
    IReadOnlyList<string> MissingCodes,
    string? Note)
{
    /// <summary>
    /// Fallback for a completion that omitted the verdict. Learning still rejects
    /// an empty structure independently of the model's answer.
    /// </summary>
    public static MaterialSufficiencyDto Sufficient { get; } = new(
        IsSufficient: true,
        IsOffTopic: false,
        MissingCodes: [],
        Note: null);
}
