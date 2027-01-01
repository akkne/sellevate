using System.ComponentModel.DataAnnotations;

namespace Sellevate.Learning.Features.Techniques.Models;

public sealed record TechniqueRecommendationRequest(
    [Required, MaxLength(500)] string Goal,
    [Required, RegularExpression("^(ru|en)$")] string Language,
    string[]? Tags = null,
    bool TeamOnly = false);

public sealed record TechniqueRecommendationDto(TechniqueCardDto? Technique, string? Reason);
