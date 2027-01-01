namespace Sellevate.Ai.Features.Quotas.Constants;

/// <summary>
/// Stable error strings for the HTTP responses produced by <c>AiQuotaExceptionHandler</c>.
/// </summary>
public static class AiQuotaFailureMessages
{
    /// <summary>Body of the 429 an organization gets when its allowance is spent.</summary>
    public const string QuotaReached = "Organization AI quota reached";

    /// <summary>Body of the 400 response when the metered operation has no organization.</summary>
    public const string OrganizationRequired = "An organization is required for metered AI calls.";
}
