namespace Sellevate.Identity.Eventing;

/// <summary>Payloads used by the local organization projection.</summary>
public sealed record OrganizationCreatedEvent(Guid OrganizationId, string Name, string Slug);

public sealed record OrganizationUpdatedEvent(Guid OrganizationId, string Name, string Slug, string Status);

public sealed record OrganizationSuspendedEvent(Guid OrganizationId, string Name);
