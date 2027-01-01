using Sellevate.Ai.Features.Quotas.Models;

namespace Sellevate.Ai.Features.Quotas;

/// <summary>Batch jobs share a request scope with interactive calls. Each async flow owns its classification.</summary>
internal sealed class AiWorkloadContext
{
    private readonly AsyncLocal<AiWorkloadClass> _current = new();

    public AiWorkloadClass Current => _current.Value;

    public async Task<T> RunBatchAsync<T>(Func<Task<T>> operation)
    {
        var previous = _current.Value;
        _current.Value = AiWorkloadClass.Batch;
        try
        {
            return await operation();
        }
        finally
        {
            _current.Value = previous;
        }
    }
}
