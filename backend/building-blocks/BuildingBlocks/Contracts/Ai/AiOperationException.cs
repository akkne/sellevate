namespace Sellevate.BuildingBlocks.Contracts.Ai;

public enum AiFailure
{
    InvalidRequest,
    QuotaExceeded,
    PaymentRequired,
    RateLimited,
    Authentication,
    Provider,
    AccessDenied
}

/// <summary>Errors passed between modules do not carry prompt text, credentials, or raw provider responses.</summary>
public sealed class AiOperationException(AiFailure failure, int? upstreamStatusCode = null)
    : InvalidOperationException($"Не удалось выполнить операцию ИИ ({failure}).")
{
    public AiFailure Failure { get; } = failure;
    public int? UpstreamStatusCode { get; } = upstreamStatusCode;
}
