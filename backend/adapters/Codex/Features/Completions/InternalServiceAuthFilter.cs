using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Sellevate.Codex.Features.Completions;

public sealed class InternalServiceAuthFilter(IConfiguration configuration) : IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var secret = configuration["InternalAuth:ServiceSecret"];
        var supplied = context.HttpContext.Request.Headers["X-Internal-Service-Secret"];
        if (string.IsNullOrWhiteSpace(secret)
            || secret.TrimStart().StartsWith("INJECTED_FROM_ENV", StringComparison.OrdinalIgnoreCase)
            || secret.TrimStart().StartsWith("CHANGE_ME", StringComparison.OrdinalIgnoreCase)
            || secret.TrimStart().StartsWith("REPLACE_WITH_", StringComparison.OrdinalIgnoreCase)
            || supplied.Count != 1
            || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(supplied.ToString())))
        {
            context.Result = new StatusCodeResult(StatusCodes.Status403Forbidden);
        }
    }
}
