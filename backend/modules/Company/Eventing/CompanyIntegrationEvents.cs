namespace Sellevate.Company.Eventing;

/// <summary>Notification deduplicates a reminder by organization, company and due date.</summary>
public sealed record CompanyFollowUpDueEvent(
    Guid CompanyId,
    Guid UserId,
    string CompanyName,
    DateTime NextActionAt,
    string? Note);
