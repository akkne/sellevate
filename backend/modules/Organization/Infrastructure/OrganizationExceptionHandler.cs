using Microsoft.AspNetCore.Diagnostics;
using Sellevate.Organization.Features.Organizations.Exceptions;

namespace Sellevate.Organization.Infrastructure;

internal sealed class OrganizationExceptionHandler : IExceptionHandler
{
    public ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not OrganizationAccessDeniedException)
        {
            return ValueTask.FromResult(false);
        }

        httpContext.Response.StatusCode = StatusCodes.Status403Forbidden;
        return ValueTask.FromResult(true);
    }
}
