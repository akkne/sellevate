namespace Sellevate.BuildingBlocks.Contracts.Ai;

/// <summary>
/// <see cref="ILearningAi.StructureAsync"/> returns the extracted structure and
/// the model's sufficiency assessment together. Both describe the same reading of the
/// material, so Learning can validate it without a second model call.
/// </summary>
public sealed record StructuredMaterialDto(
    ExtractedContentStructureDto Structure,
    MaterialSufficiencyDto Sufficiency);
