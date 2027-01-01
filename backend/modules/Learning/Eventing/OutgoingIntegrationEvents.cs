namespace Sellevate.Learning.Eventing;

public sealed record ExerciseCompletedEvent(Guid UserId, string ExerciseType, int Score, bool IsCorrect, Guid AttemptId);

public sealed record LessonCompletedEvent(Guid UserId, Guid LessonId, int BestScore);

public sealed record SkillCompletedEvent(Guid UserId, Guid SkillId);

public sealed record AssignmentIssuedEvent(
    Guid AssignmentId,
    Guid UserId,
    string Title,
    string? Goal,
    DateTime? Deadline,
    bool IsReconciliation = false);

public sealed record AssignmentDeadlineApproachingEvent(
    Guid AssignmentId,
    Guid UserId,
    string Title,
    DateTime Deadline);

public sealed record AssignmentReminderEvent(
    Guid AssignmentId,
    Guid UserId,
    string Title,
    DateTime? Deadline,
    DateTime RequestedAt,
    Guid RequestId);

public sealed record AssignmentDeadlineDigestEvent(
    Guid AssignmentId,
    Guid AdministratorUserId,
    string Title,
    DateTime Deadline,
    int NotStartedCount,
    IReadOnlyList<string> NotStartedNames);

public sealed record DialogReviewDisputedEvent(
    Guid NoteId,
    Guid AdministratorUserId,
    Guid SubjectUserId,
    string? SubjectDisplayName,
    string SessionId,
    int? DisputedScore,
    string Comment);

public sealed record AssignmentProgressChangedEvent(
    Guid AssignmentId,
    Guid UserId,
    string PreviousStatus,
    string Status,
    int? BestScore,
    int AttemptCount);

public sealed record DialogReviewCommentedEvent(
    Guid NoteId,
    Guid UserId,
    string SessionId,
    string? QuotedText,
    string Comment);

public sealed record DialogReviewResolvedEvent(
    Guid NoteId,
    Guid UserId,
    string SessionId,
    string Outcome,
    int? DisputedScore,
    int? AdjustedScore,
    string? Resolution);
