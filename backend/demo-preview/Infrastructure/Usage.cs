using Sellevate.Ai.Features.Quotas.Models;
using Sellevate.Ai.Features.Quotas.Services.Abstract;

namespace Sellevate.Demo.Infrastructure;

/// <summary>Tracks the three fictional companies' aggregate usage across tab resets until the process exits.</summary>
internal sealed class DemoUsage
{
    private readonly Dictionary<string, Counter> _companies = new()
    {
        ["homes"] = new(),
        ["freight"] = new(),
        ["software"] = new(),
    };

    internal Counter For(string id) => _companies[id];

    internal sealed class Counter
    {
        public long Tokens;
        public long Characters;
        public int Seconds;
    }
}

internal sealed class LimitReached : Exception;

internal sealed class Meter(DemoUsage usage) : IAiSpendMeter
{
    private DemoUsage.Counter? _company;
    private DemoUsage.Counter Company => _company ?? throw new InvalidOperationException();

    public void Select(string id) => _company = usage.For(id);
    public AiWorkloadClass WorkloadClass => AiWorkloadClass.Interactive;

    public Task<bool> HasLlmAllowanceAsync(AiWorkloadClass workload, CancellationToken token = default)
        => Task.FromResult(Interlocked.Read(ref Company.Tokens) < 3_000_000);

    public async Task EnsureLlmAllowanceAsync(string operation, CancellationToken token = default)
    {
        if (!await HasLlmAllowanceAsync(WorkloadClass, token))
        {
            throw new LimitReached();
        }
    }

    public Task RecordLlmUsageAsync(string model, int promptTokens, int completionTokens, bool wasEstimated, CancellationToken token = default)
    {
        Interlocked.Add(ref Company.Tokens, promptTokens + (long)completionTokens);
        return Task.CompletedTask;
    }

    public Task RecordSpeechUsageAsync(string kind, string provider, int characterCount, CancellationToken token = default)
    {
        Interlocked.Add(ref Company.Characters, characterCount);
        return Task.CompletedTask;
    }

    public int EstimateTokens(string text) => EstimateTokensFromLength(text.Length);
    public int EstimateTokensFromLength(int count) => (count + 1) / 2;

    public Task ReserveVoiceSecondsAsync(int seconds, CancellationToken token = default)
    {
        if (Interlocked.Add(ref Company.Seconds, seconds) > 7200)
        {
            Interlocked.Add(ref Company.Seconds, -seconds);
            throw new LimitReached();
        }
        return Task.CompletedTask;
    }

    /// <summary>Charges the measured duration even when it exceeds the estimate. A cancelled request releases its reservation.</summary>
    public void SettleVoice(int reserved, int actual) => Interlocked.Add(ref Company.Seconds, actual - reserved);

    public Task RefundVoiceSecondsAsync(int seconds, CancellationToken token = default)
    {
        SettleVoice(seconds, 0);
        return Task.CompletedTask;
    }

    public Task<(int DaySeconds, int MonthSeconds)> GetVoiceSecondsAsync(CancellationToken token = default)
    {
        var seconds = Volatile.Read(ref Company.Seconds);
        return Task.FromResult((seconds, seconds));
    }
}
