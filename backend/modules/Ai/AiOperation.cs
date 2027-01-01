using System.Security.Claims;
using Sellevate.Ai.Features.Dialog.Models;
using Sellevate.Ai.Features.Quotas.Models;
using Sellevate.BuildingBlocks.Contracts.Ai;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Ai;

/// <summary>Validates the trusted call scope and keeps upstream payloads behind the AI boundary.</summary>
internal sealed class AiOperation(ITenantContext tenant, IHttpContextAccessor httpContext, ILogger<AiOperation> logger)
{
    public Guid RequireAccount()
    {
        var principal = httpContext.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated != true ||
            !Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var account) ||
            account == Guid.Empty ||
            (tenant.OrganizationId is null && !tenant.IsPlatformWide && !DemoCallers.IsDemoCaller(principal)))
        {
            throw new AiOperationException(AiFailure.AccessDenied);
        }

        return account;
    }

    public async Task<T> RunAsync<T>(Func<Task<T>> operation, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (tenant.OrganizationId is null && !tenant.IsPlatformWide && !tenant.IsSystem)
        {
            throw new AiOperationException(AiFailure.AccessDenied);
        }

        try
        {
            return await operation();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (AiOperationException)
        {
            throw;
        }
        catch (Exception exception)
        {
            var failure = exception switch
            {
                AiQuotaExceededException => AiFailure.QuotaExceeded,
                AiUnattributedCallException => AiFailure.AccessDenied,
                OpenAiPaymentRequiredException => AiFailure.PaymentRequired,
                OpenAiRateLimitException => AiFailure.RateLimited,
                OpenAiAuthenticationException => AiFailure.Authentication,
                NotSupportedException => AiFailure.InvalidRequest,
                _ => AiFailure.Provider
            };
            var statusCode = (exception as OpenAiRequestException)?.StatusCode;
            logger.LogWarning("AI operation failed with {Failure} ({ExceptionType}, upstream status {StatusCode})",
                failure, exception.GetType().Name, statusCode);
            throw new AiOperationException(failure, statusCode);
        }
    }
}
