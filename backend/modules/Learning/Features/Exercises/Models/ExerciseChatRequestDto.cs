namespace Sellevate.Learning.Features.Exercises.Models;

public record ExerciseChatRequestDto(string Message);

public sealed record ExerciseVoiceRequestDto(string Message, Guid Connection);
