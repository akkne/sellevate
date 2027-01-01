namespace Sellevate.Analytics.Features.Funnels.Models;

public sealed record UserRegisteredEvent(Guid UserId, string Email, string DisplayName, string? AvatarKey);

public sealed record ExerciseCompletedEvent(Guid UserId, string ExerciseType, int Score, bool IsCorrect, Guid AttemptId);

public sealed record ExperiencePointsGrantedEvent(Guid UserId, int Amount, string Source, Guid GrantId);

public sealed record AssignmentIssuedEvent(
    Guid AssignmentId,
    Guid UserId,
    string Title,
    string? Goal,
    DateTime? Deadline,
    bool IsReconciliation = false);

public sealed record AssignmentProgressChangedEvent(
    Guid AssignmentId,
    Guid UserId,
    string PreviousStatus,
    string Status,
    int? BestScore,
    int AttemptCount);
