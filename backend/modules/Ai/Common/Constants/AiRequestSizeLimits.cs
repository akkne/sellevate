namespace Sellevate.Ai.Common.Constants;

/// <summary>
/// The AI adapters validate calls from Company and Learning before contacting a provider.
/// These limits bound token costs and keep oversized inputs out of the model's context window.
/// </summary>
public static class AiRequestSizeLimits
{
    /// <summary>
    /// Characters of caller-supplied prose a single request may carry: a graded answer, a company
    /// description, a raw call log.
    /// </summary>
    public const int MaximumPromptTextCharacters = 16_000;

    /// <summary>
    /// Upper bound for a source document or combined context. Module calls reject
    /// oversized requests. The material extractor also caps its input defensively.
    /// </summary>
    public const int MaximumSourceMaterialCharacters = 60_000;

    /// <summary>Dialog sessions one readiness request may ask about.</summary>
    public const int MaximumSessionIdsPerRequest = 50;
}
