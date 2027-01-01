using System.Text.Json;

namespace Sellevate.BuildingBlocks.Contracts.Ai;

/// <summary>
/// AI returns the exercise type and its content in the import bundle format.
/// Learning owns the schema for each type. It passes the <see cref="JsonElement"/>
/// to <c>ExerciseContentValidator</c> and discards exercises that fail validation.
/// </summary>
public sealed record GeneratedExerciseDto(string Type, JsonElement Content);
