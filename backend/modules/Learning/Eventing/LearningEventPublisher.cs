using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;

namespace Sellevate.Learning.Eventing;

internal sealed class LearningEventPublisher(IModuleEvents events) : ILearningEventPublisher
{
    public Task PublishExerciseCompletedAsync(ExerciseCompletedEvent payload, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        events.Raise(Topics.ExerciseCompleted, payload);
        return Task.CompletedTask;
    }

    public Task PublishLessonCompletedAsync(LessonCompletedEvent payload, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        events.Raise(Topics.LessonCompleted, payload);
        return Task.CompletedTask;
    }

    public Task PublishSkillCompletedAsync(SkillCompletedEvent payload, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        events.Raise(Topics.SkillCompleted, payload);
        return Task.CompletedTask;
    }

    public Task PublishAssignmentIssuedAsync(
        AssignmentIssuedEvent payload,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        events.Raise(Topics.AssignmentIssued, payload);
        return Task.CompletedTask;
    }

    public Task PublishAssignmentDeadlineApproachingAsync(
        AssignmentDeadlineApproachingEvent payload,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        events.Raise(Topics.AssignmentDeadlineApproaching, payload);
        return Task.CompletedTask;
    }

    public Task PublishAssignmentDeadlineDigestAsync(
        AssignmentDeadlineDigestEvent payload,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        events.Raise(Topics.AssignmentDeadlineDigest, payload);
        return Task.CompletedTask;
    }

    public Task PublishDialogReviewDisputedAsync(
        DialogReviewDisputedEvent payload,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        events.Raise(Topics.DialogReviewDisputed, payload);
        return Task.CompletedTask;
    }

    public Task PublishAssignmentProgressChangedAsync(
        AssignmentProgressChangedEvent payload,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        events.Raise(Topics.AssignmentProgressChanged, payload);
        return Task.CompletedTask;
    }

    public Task PublishDialogReviewCommentedAsync(
        DialogReviewCommentedEvent payload,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        events.Raise(Topics.DialogReviewCommented, payload);
        return Task.CompletedTask;
    }

    public Task PublishDialogReviewResolvedAsync(
        DialogReviewResolvedEvent payload,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        events.Raise(Topics.DialogReviewResolved, payload);
        return Task.CompletedTask;
    }
}
