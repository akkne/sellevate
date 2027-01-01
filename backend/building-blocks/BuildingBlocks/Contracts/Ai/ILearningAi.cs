namespace Sellevate.BuildingBlocks.Contracts.Ai;

/// <summary>Metered AI operations for training. Organization and identity come from the trusted scope.</summary>
public interface ILearningAi
{
    bool IsChatConfigured { get; }
    bool IsSpeechConfigured { get; }

    Task<ExerciseEvaluationResult> EvaluateAsync(EvaluateExerciseRequestDto request, CancellationToken cancellationToken = default);
    Task<bool> HasBatchAllowanceAsync(CancellationToken cancellationToken = default);

    Task<StructuredMaterialDto> StructureAsync(StructureMaterialRequestDto request, CancellationToken cancellationToken = default);
    Task<GeneratedLessonDto> GenerateAsync(GenerateExercisesRequestDto request, CancellationToken cancellationToken = default);
    Task<RewrittenExerciseDto> RewriteExerciseAsync(AdaptExerciseRequestDto request, CancellationToken cancellationToken = default);
    Task<ExerciseReviewDto> ReviewExerciseAsync(AdaptExerciseRequestDto request, CancellationToken cancellationToken = default);

    Task<string> GenerateTextAsync(string systemPrompt, string userPrompt, CancellationToken cancellationToken = default);

    Task<AiChatReply> SendChatMessageAsync(
        string systemPrompt,
        IReadOnlyList<AiChatMessage> history,
        CancellationToken cancellationToken = default);

    IAsyncEnumerable<string> StreamChatMessageAsync(
        string systemPrompt,
        IReadOnlyList<AiChatMessage> history,
        CancellationToken cancellationToken = default);

    /// <summary>The caller owns the returned WAV stream.</summary>
    Task<Stream> SynthesizeSpeechAsync(string text, string? voiceId, CancellationToken cancellationToken = default);

    /// <summary>Only the current authenticated learner's connection can be inspected.</summary>
    Task<ExerciseCallAllowance> ReadExerciseCallAsync(Guid exerciseId, Guid connection, CancellationToken cancellationToken = default);
}

public sealed record AiChatMessage(string Role, string Content);
public sealed record AiChatReply(string Content, bool IsStopSignal);
public sealed record ExerciseCallAllowance(long RemainingMs, bool Connected);
