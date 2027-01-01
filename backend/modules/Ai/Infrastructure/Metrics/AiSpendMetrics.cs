using Prometheus;

namespace Sellevate.Ai.Infrastructure.Metrics;

/// <summary>
/// AI records provider usage at the point of use. The API exposes platform totals
/// from the shared Prometheus registry. Keep labels limited to known usage kinds
/// and resources to bound cardinality and avoid exposing customer IDs.
/// <c>GET /admin/ai-usage</c> reads per-organization figures from <c>AiUsageRecords</c>.
/// </summary>
public static class AiSpendMetrics
{
    public static readonly Counter LlmTokens = Prometheus.Metrics.CreateCounter(
        "ai_llm_tokens_total",
        "LLM tokens spent across all organizations, split into prompt and completion.",
        new CounterConfiguration { LabelNames = ["direction"] });

    public static readonly Counter LlmCalls = Prometheus.Metrics.CreateCounter(
        "ai_llm_calls_total",
        "LLM completions across all organizations, split by whether the token count was reported or estimated.",
        new CounterConfiguration { LabelNames = ["accounting"] });

    public static readonly Counter SpeechCharacters = Prometheus.Metrics.CreateCounter(
        "ai_speech_characters_total",
        "Characters synthesized or transcribed across all organizations.",
        new CounterConfiguration { LabelNames = ["kind"] });

    /// <summary>
    /// Calls refused because an organization had spent its allowance. A rising line here is a
    /// commercial signal, not an incident — which is why the block that raises it logs at
    /// Information and this metric exists instead of an alert.
    /// </summary>
    public static readonly Counter QuotaRefusals = Prometheus.Metrics.CreateCounter(
        "ai_quota_refusals_total",
        "Calls refused because an organization reached its allowance.",
        new CounterConfiguration { LabelNames = ["resource", "period"] });
}
