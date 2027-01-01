namespace Sellevate.Organization.Eventing;

/// <summary>Registry changes update Identity's login projection in the same SQL transaction.</summary>
public sealed record OrganizationCreatedEvent(Guid OrganizationId, string Name, string Slug);

public sealed record OrganizationUpdatedEvent(Guid OrganizationId, string Name, string Slug, string Status);

public sealed record OrganizationSuspendedEvent(Guid OrganizationId, string Name);

/// <summary>Full profile shared with Learning and AI in the current tenant transaction.</summary>
public sealed record OrganizationProfileUpdatedEvent(
    Guid OrganizationId,
    string? Product,
    string? Icp,
    string? Tone,
    string ObjectionsJson,
    string ScriptJson,
    string GlossaryJson,
    string BannedClaimsJson,
    DateTime UpdatedAt);
