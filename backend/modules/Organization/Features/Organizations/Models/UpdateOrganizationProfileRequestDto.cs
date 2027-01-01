namespace Sellevate.Organization.Features.Organizations.Models;

/// <summary>
/// The target organization comes from <c>ITenantContext</c> populated from a validated JWT.
/// </summary>
public sealed record UpdateOrganizationProfileRequestDto(
    string? Product,
    string? Icp,
    IReadOnlyList<OrganizationObjectionDto>? Objections,
    IReadOnlyList<string>? ScriptStages,
    string? Tone,
    IReadOnlyDictionary<string, string>? Glossary,
    IReadOnlyList<string>? BannedClaims);
