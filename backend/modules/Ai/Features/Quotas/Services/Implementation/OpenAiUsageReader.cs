using System.Text.Json;

namespace Sellevate.Ai.Features.Quotas.Services.Implementation;

/// <summary>
/// <c>OpenAiChatService</c> and <c>AiEvaluationStrategyBase</c> share this parser
/// for provider-reported <c>usage</c> so chat and grading count tokens consistently.
/// </summary>
internal static class OpenAiUsageReader
{
    public static AiCompletionUsage? Read(JsonElement root)
    {
        if (!root.TryGetProperty("usage", out var usage) || usage.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var promptTokens = ReadTokenCount(usage, "prompt_tokens") ?? ReadTokenCount(usage, "promptTokens");
        var completionTokens = ReadTokenCount(usage, "completion_tokens") ?? ReadTokenCount(usage, "completionTokens");

        if (promptTokens is null && completionTokens is null)
        {
            return null;
        }

        return new AiCompletionUsage(promptTokens ?? 0, completionTokens ?? 0);
    }

    public static AiCompletionUsage? Read(string responseBody)
    {
        try
        {
            using var document = JsonDocument.Parse(responseBody);
            return Read(document.RootElement);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static int? ReadTokenCount(JsonElement usage, string propertyName) =>
        usage.TryGetProperty(propertyName, out var value) && value.TryGetInt32(out var count) ? count : null;
}

internal sealed record AiCompletionUsage(int PromptTokens, int CompletionTokens);
