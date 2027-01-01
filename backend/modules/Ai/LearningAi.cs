using System.Runtime.CompilerServices;
using System.Text.Json;
using Sellevate.Ai.Common.Constants;
using Sellevate.Ai.Features.ContentAdaptation.Services.Abstract;
using Sellevate.Ai.Features.ContentGeneration.Services.Abstract;
using Sellevate.Ai.Features.Dialog.Models;
using Sellevate.Ai.Features.Dialog.Services.Abstract;
using Sellevate.Ai.Features.Evaluation.Services.Abstract;
using Sellevate.Ai.Features.Quotas;
using Sellevate.Ai.Features.Quotas.Models;
using Sellevate.Ai.Features.Quotas.Services.Abstract;
using Sellevate.Ai.Features.Voice.Services.Abstract;
using Sellevate.Ai.Infrastructure.Data;
using Sellevate.BuildingBlocks.Contracts.Ai;

namespace Sellevate.Ai;

internal sealed class LearningAi(
    AiOperation operation,
    AiWorkloadContext workload,
    AiDbContext database,
    IAiSpendMeter meter,
    IExerciseEvaluationService evaluation,
    IMaterialStructuringService structuring,
    IExerciseGenerationService generation,
    IExerciseRewriteService rewrite,
    IExerciseReviewService review,
    IOpenAiChatService chat,
    ITtsRouter speech,
    ICallAllowanceService allowances,
    TimeProvider clock) : ILearningAi
{
    public bool IsChatConfigured => chat.IsConfigured;
    public bool IsSpeechConfigured => speech.IsConfigured;

    public Task<ExerciseEvaluationResult> EvaluateAsync(EvaluateExerciseRequestDto request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.ExerciseType)
            || request.UserAnswer.ValueKind == JsonValueKind.Undefined
            || request.UserAnswer.GetRawText().Length > AiRequestSizeLimits.MaximumPromptTextCharacters)
        {
            throw new AiOperationException(AiFailure.InvalidRequest);
        }

        return operation.RunAsync(() => evaluation.EvaluateAsync(request, cancellationToken), cancellationToken);
    }

    public Task<bool> HasBatchAllowanceAsync(CancellationToken cancellationToken = default)
        => operation.RunAsync(async () =>
        {
            await using var scope = await AiTenantTransactionScope.BeginReadAsync(database, cancellationToken);
            return await meter.HasLlmAllowanceAsync(AiWorkloadClass.Batch, cancellationToken);
        }, cancellationToken);

    public Task<StructuredMaterialDto> StructureAsync(StructureMaterialRequestDto request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Material)
            || request.Material.Length > AiRequestSizeLimits.MaximumSourceMaterialCharacters)
        {
            throw new AiOperationException(AiFailure.InvalidRequest);
        }

        return RunBatchAsync(() => structuring.ExtractAsync(request, cancellationToken), cancellationToken);
    }

    public Task<GeneratedLessonDto> GenerateAsync(GenerateExercisesRequestDto request, CancellationToken cancellationToken = default)
    {
        if (request.Structure is null)
        {
            throw new AiOperationException(AiFailure.InvalidRequest);
        }

        return RunBatchAsync(() => generation.GenerateAsync(request, cancellationToken), cancellationToken);
    }

    public Task<RewrittenExerciseDto> RewriteExerciseAsync(AdaptExerciseRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.ExerciseType))
        {
            throw new AiOperationException(AiFailure.InvalidRequest);
        }

        return RunBatchAsync(() => rewrite.RewriteAsync(request, cancellationToken), cancellationToken);
    }

    public Task<ExerciseReviewDto> ReviewExerciseAsync(AdaptExerciseRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.ExerciseType))
        {
            throw new AiOperationException(AiFailure.InvalidRequest);
        }

        return RunBatchAsync(() => review.ReviewAsync(request, cancellationToken), cancellationToken);
    }

    private Task<T> RunBatchAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken)
        => operation.RunAsync(() => workload.RunBatchAsync(work), cancellationToken);

    public Task<string> GenerateTextAsync(string systemPrompt, string userPrompt, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(systemPrompt) || string.IsNullOrWhiteSpace(userPrompt)
            || (long)systemPrompt.Length + userPrompt.Length > AiRequestSizeLimits.MaximumSourceMaterialCharacters)
        {
            throw new AiOperationException(AiFailure.InvalidRequest);
        }

        return operation.RunAsync(() => chat.GenerateTextAsync(systemPrompt, userPrompt, cancellationToken), cancellationToken);
    }

    public Task<AiChatReply> SendChatMessageAsync(string systemPrompt, IReadOnlyList<AiChatMessage> history,
        CancellationToken cancellationToken = default)
        => operation.RunAsync(async () =>
        {
            var result = await chat.SendChatMessageAsync(systemPrompt, ToDialogHistory(history), cancellationToken);
            return new AiChatReply(result.Content, result.IsStopSignal);
        }, cancellationToken);

    public async IAsyncEnumerable<string> StreamChatMessageAsync(string systemPrompt, IReadOnlyList<AiChatMessage> history,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await using var iterator = await operation.RunAsync(() => Task.FromResult(
            chat.StreamChatMessageAsync(systemPrompt, ToDialogHistory(history), cancellationToken)
                .GetAsyncEnumerator(cancellationToken)), cancellationToken);

        while (await operation.RunAsync(() => iterator.MoveNextAsync().AsTask(), cancellationToken))
        {
            yield return iterator.Current;
        }
    }

    private List<DialogMessage> ToDialogHistory(IReadOnlyList<AiChatMessage> history)
        => history.Select(message => new DialogMessage
        {
            Role = message.Role,
            Content = message.Content,
            Timestamp = clock.GetUtcNow().UtcDateTime,
        }).ToList();

    public Task<Stream> SynthesizeSpeechAsync(string text, string? voiceId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new AiOperationException(AiFailure.InvalidRequest);
        }

        if (!speech.IsConfigured)
        {
            throw new AiOperationException(AiFailure.Provider);
        }

        return operation.RunAsync(() => speech.SynthesizeSpeechAsync(text, voiceId, cancellationToken), cancellationToken);
    }

    public async Task<ExerciseCallAllowance> ReadExerciseCallAsync(Guid exerciseId, Guid connection,
        CancellationToken cancellationToken = default)
    {
        var account = operation.RequireAccount();
        var allowance = await allowances.ReadAsync(account, cancellationToken);
        return allowance.ForExercise(exerciseId, connection, clock.GetUtcNow().ToUnixTimeMilliseconds());
    }
}
