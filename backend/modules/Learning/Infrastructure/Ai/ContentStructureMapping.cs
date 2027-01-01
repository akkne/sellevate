using Sellevate.BuildingBlocks.Contracts.Ai;
using Sellevate.Learning.Features.ContentGeneration.Models;

namespace Sellevate.Learning.Infrastructure.Ai;

internal static class ContentStructureMapping
{
    public static ExtractedContentStructureDto ToAiStructure(this ContentStructureDto structure)
        => new(structure.Product, structure.Icp, structure.Tone,
            structure.Objections.Select(item => new ExtractedObjectionDto(item.Text, item.BestResponse)).ToArray(),
            structure.ScriptStages, structure.Glossary, structure.BannedClaims);

    public static ContentStructureDto ToLearningStructure(this ExtractedContentStructureDto structure)
        => new(structure.Product, structure.Icp, structure.Tone,
            structure.Objections.Select(item => new ContentStructureObjectionDto(item.Text, item.BestResponse)).ToArray(),
            structure.ScriptStages, structure.Glossary, structure.BannedClaims);
}
