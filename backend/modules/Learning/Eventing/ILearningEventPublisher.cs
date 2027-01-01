namespace Sellevate.Learning.Eventing;

/// <summary>Collects learning events for dispatch during the next SaveChangesAsync.</summary>
public interface ILearningEventPublisher
{
    Task PublishExerciseCompletedAsync(ExerciseCompletedEvent payload, CancellationToken cancellationToken = default);

    Task PublishLessonCompletedAsync(LessonCompletedEvent payload, CancellationToken cancellationToken = default);

    Task PublishSkillCompletedAsync(SkillCompletedEvent payload, CancellationToken cancellationToken = default);

    Task PublishAssignmentIssuedAsync(AssignmentIssuedEvent payload, CancellationToken cancellationToken = default);

    Task PublishAssignmentDeadlineApproachingAsync(
        AssignmentDeadlineApproachingEvent payload,
        CancellationToken cancellationToken = default);

    Task PublishAssignmentDeadlineDigestAsync(
        AssignmentDeadlineDigestEvent payload,
        CancellationToken cancellationToken = default);

    Task PublishDialogReviewDisputedAsync(
        DialogReviewDisputedEvent payload,
        CancellationToken cancellationToken = default);

    Task PublishAssignmentProgressChangedAsync(
        AssignmentProgressChangedEvent payload,
        CancellationToken cancellationToken = default);

    Task PublishDialogReviewCommentedAsync(
        DialogReviewCommentedEvent payload,
        CancellationToken cancellationToken = default);

    Task PublishDialogReviewResolvedAsync(
        DialogReviewResolvedEvent payload,
        CancellationToken cancellationToken = default);
}
