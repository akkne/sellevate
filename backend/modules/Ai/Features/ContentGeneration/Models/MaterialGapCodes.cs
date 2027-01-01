using Sellevate.BuildingBlocks.Contracts.Ai;
namespace Sellevate.Ai.Features.ContentGeneration.Models;

/// <summary>
/// The model reports missing material using a closed vocabulary.
/// AI discards invented codes. Learning maps known codes to its own Russian wording
/// in <c>ContentSufficiencyCodes</c> so the model cannot request unsupported uploads.
/// </summary>
public static class MaterialGapCodes
{
    /// <summary>The material is not about selling at all — a recipe, a manual, a policy document.</summary>
    public const string OffTopic = "off_topic";

    /// <summary>There is material, and there is not enough of it to build a lesson from.</summary>
    public const string TooShort = "too_short";

    /// <summary>Nothing says what the company sells.</summary>
    public const string NoProduct = "no_product";

    /// <summary>Nothing says who they sell it to.</summary>
    public const string NoIcp = "no_icp";

    /// <summary>No objection a client actually voices appears anywhere in it.</summary>
    public const string NoObjections = "no_objections";

    /// <summary>No call script, no stages, nothing about how a conversation is meant to go.</summary>
    public const string NoScript = "no_script";

    /// <summary>Abstractions only — no live wording, no quoted lines, nothing to build an exercise on.</summary>
    public const string NoExamples = "no_examples";

    public static readonly string[] All =
    [
        OffTopic,
        TooShort,
        NoProduct,
        NoIcp,
        NoObjections,
        NoScript,
        NoExamples
    ];

    public static bool IsKnown(string? code) => code is not null && All.Contains(code);
}
