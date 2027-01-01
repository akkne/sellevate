namespace Sellevate.Organization.Features.Organizations.Models;

/// <summary>
/// The profile of the currently authenticated organization. Its ID is omitted from the public DTO.
/// </summary>
public sealed record OrganizationProfileDto(
    string? Product,
    string? Icp,
    IReadOnlyList<OrganizationObjectionDto> Objections,
    IReadOnlyList<string> ScriptStages,
    string? Tone,
    IReadOnlyDictionary<string, string> Glossary,
    IReadOnlyList<string> BannedClaims,
    DateTime CreatedAt,
    DateTime UpdatedAt);
