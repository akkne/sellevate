using Microsoft.AspNetCore.Diagnostics;
using Sellevate.Ai.Features.Quotas.Constants;
using Sellevate.Ai.Features.Quotas.Models;

namespace Sellevate.Ai.Features.Quotas;

/// <summary>
/// The host invokes this <see cref="IExceptionHandler"/> for AI quota failures.
/// A spent organization allowance returns 429. A metered operation without an
/// organization in the trusted scope returns 400. Provider billing failures are
/// handled separately.
/// </summary>
internal sealed class AiQuotaExceptionHandler(ILogger<AiQuotaExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        switch (exception)
        {
            case AiQuotaExceededException quotaExceeded:
                httpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await httpContext.Response.WriteAsJsonAsync(
                    new
                    {
                        error = AiQuotaFailureMessages.QuotaReached,
                        resource = quotaExceeded.Resource,
                        period = quotaExceeded.Period,
                        used = quotaExceeded.Used,
                        limit = quotaExceeded.Limit,
                    },
                    cancellationToken);
                return true;

            case AiUnattributedCallException unattributed:
                logger.LogWarning(unattributed, "Rejected an unattributed metered call to {Path}", httpContext.Request.Path);
                httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
                await httpContext.Response.WriteAsJsonAsync(
                    new { error = AiQuotaFailureMessages.OrganizationRequired },
                    cancellationToken);
                return true;

            default:
                return false;
        }
    }
}
