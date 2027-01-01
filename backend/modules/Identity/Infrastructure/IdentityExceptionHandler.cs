using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Sellevate.Identity.Features.Auth.Exceptions;

namespace Sellevate.Identity.Infrastructure;

/// <summary>
/// Turns the domain exceptions this service throws into ProblemDetails responses, and everything else
/// into a 500. Exception messages are echoed to the caller only below 500: a 4xx message is written for
/// a human to act on. Exception messages and provider payloads stay out of the log.
///
/// Only exception types this service defines may be mapped below 500. Matching a framework type such as
/// <see cref="InvalidOperationException"/> is not safe here: Entity Framework raises it for transient
/// database failures, so a mapping like that turns an outage into a 400 and tells the browser the user's
/// input was at fault.
/// </summary>
internal sealed class IdentityExceptionHandler(ILogger<IdentityExceptionHandler> logger) : IExceptionHandler
{
    /// <summary>
    /// The exception middleware stores the failed endpoint on its exception feature.
    /// Log exception types only. Messages, nested exceptions and custom properties can
    /// contain recipient addresses, verification codes and invitation links.
    /// </summary>
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var endpoint = httpContext.Features.Get<IExceptionHandlerFeature>()?.Endpoint ?? httpContext.GetEndpoint();
        var action = endpoint?.Metadata.GetMetadata<ControllerActionDescriptor>();
        if (action?.ControllerTypeInfo.Assembly != typeof(IdentityModule).Assembly)
        {
            return false;
        }

        var (statusCode, title) = exception switch
        {
            UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, "Unauthorized"),
            EmailNotVerifiedException => (StatusCodes.Status403Forbidden, "Email not verified"),
            OrganizationSuspendedException => (StatusCodes.Status403Forbidden, "Organization suspended"),
            EmailVerificationCooldownException => (StatusCodes.Status429TooManyRequests, "Too many requests"),
            EmailAlreadyRegisteredException => (StatusCodes.Status400BadRequest, "Bad request"),
            KeyNotFoundException => (StatusCodes.Status404NotFound, "Not found"),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred")
        };

        var level = statusCode == StatusCodes.Status500InternalServerError ? LogLevel.Error : LogLevel.Warning;
        logger.Log(level,
            "Identity action {Controller}.{Action} failed StatusCode={StatusCode} ActorId={ActorId} "
            + "ExceptionType={ExceptionType} CauseType={CauseType}",
            action.ControllerName, action.ActionName, statusCode, IdentityLogFields.ActorId(httpContext.User),
            exception.GetType().Name, exception.GetBaseException().GetType().Name);

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = statusCode < 500 ? exception.Message : null
        };

        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);
        return true;
    }
}
