using System.Text.Json;

namespace Sellevate.BuildingBlocks.Contracts.Ai;

public sealed record EvaluateExerciseRequestDto(
    string ExerciseType,
    string? SystemPrompt,
    JsonElement ExerciseContent,
    JsonElement UserAnswer);
