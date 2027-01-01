namespace Sellevate.BuildingBlocks.Contracts.Ai;

/// <summary>
/// An objection extracted from the uploaded material. The fields match
/// <c>OrganizationObjectionSnapshot</c> so Learning can reuse the extracted response
/// when rendering an organization profile.
/// </summary>
public sealed record ExtractedObjectionDto(string Text, string? BestResponse);
