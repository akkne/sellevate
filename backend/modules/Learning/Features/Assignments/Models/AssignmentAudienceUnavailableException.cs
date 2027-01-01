namespace Sellevate.Learning.Features.Assignments.Models;

/// <summary>
/// Identity's roster query failed. Learning cannot determine the audience safely,
/// so the API returns HTTP 503 and the administrator can retry.
/// </summary>
public sealed class AssignmentAudienceUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);
