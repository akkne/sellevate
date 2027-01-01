namespace Sellevate.Organization.Features.Organizations.Models;

/// <summary>
/// Learning extracts the structure from a customer document. A tenant administrator chooses
/// which fields to promote. Only Organization can write the profile. The public input contract
/// is kept independent of changes to internal Learning or AI records.
/// </summary>
public sealed record ExtractedProfileDraftDto(
    string? Product,
    string? Icp,
    string? Tone,
    IReadOnlyList<ExtractedProfileObjectionDto>? Objections,
    IReadOnlyList<string>? ScriptStages,
    IReadOnlyDictionary<string, string>? Glossary,
    IReadOnlyList<string>? BannedClaims);
