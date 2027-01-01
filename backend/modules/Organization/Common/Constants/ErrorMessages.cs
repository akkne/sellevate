namespace Sellevate.Organization.Common.Constants;

/// <summary>
/// The messages this service puts in a response body or an exception. Held here rather than at the
/// throw site so the wording a customer sees cannot drift between two paths that fail for the same
/// reason.
/// </summary>
public static class ErrorMessages
{
    /// <summary>Phase 40.29. An apply request with no draft in it has nothing to promote.</summary>
    public const string OrganizationProfileDraftRequired = "draft is required.";
}
