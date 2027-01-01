using System.Runtime.CompilerServices;
using Sellevate.BuildingBlocks.Contracts.Ai;

namespace Sellevate.Learning.Infrastructure.Ai;

/// <summary>Adapts history and typed AI failures to the existing learning dialogue rules.</summary>
internal sealed class AiChatClient(ILearningAi ai) : IOpenAiChatService
{
    public bool IsConfigured => ai.IsChatConfigured;

    public async Task<ChatMessageResult> SendChatMessageAsync(
        string systemPrompt,
        List<DialogMessage> conversationHistory,
        CancellationToken cancellationToken = default)
    {
        var result = await TranslateAsync(() =>
            ai.SendChatMessageAsync(systemPrompt, Map(conversationHistory), cancellationToken));
        return new ChatMessageResult { Content = result.Content, IsStopSignal = result.IsStopSignal };
    }

    public Task<string> GenerateTextAsync(
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken = default)
        => TranslateAsync(() => ai.GenerateTextAsync(systemPrompt, userPrompt, cancellationToken));

    public async IAsyncEnumerable<string> StreamChatMessageAsync(
        string systemPrompt,
        List<DialogMessage> conversationHistory,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await using var iterator = await TranslateAsync(() => Task.FromResult(
            ai.StreamChatMessageAsync(systemPrompt, Map(conversationHistory), cancellationToken)
                .GetAsyncEnumerator(cancellationToken)));
        while (await TranslateAsync(() => iterator.MoveNextAsync().AsTask()))
        {
            if (!string.IsNullOrEmpty(iterator.Current))
            {
                yield return iterator.Current;
            }
        }
    }

    private static AiChatMessage[] Map(IEnumerable<DialogMessage> history)
        => history.Select(message => new AiChatMessage(message.Role, message.Content)).ToArray();

    private static async Task<T> TranslateAsync<T>(Func<Task<T>> operation)
    {
        try
        {
            return await operation();
        }
        catch (AiOperationException exception)
        {
            throw exception.Failure switch
            {
                AiFailure.PaymentRequired => new OpenAiPaymentRequiredException("AI service requires payment."),
                AiFailure.QuotaExceeded or AiFailure.RateLimited => new OpenAiRateLimitException("AI service rate limit exceeded."),
                AiFailure.Authentication => new OpenAiAuthenticationException("AI service authentication failed."),
                _ => new OpenAiRequestException("AI provider error", exception.UpstreamStatusCode),
            };
        }
    }
}
