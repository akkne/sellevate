using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.Gamification.Features.Gamification.Services.Abstract;
using Sellevate.Gamification.Features.Gamification.Services.Implementation;
using ActivityTypes = Sellevate.BuildingBlocks.Eventing.Topics;

namespace Sellevate.Gamification.Eventing;

/// <summary>Bind the reward to the original exercise attempt, lesson, skill or dialog session.</summary>
internal sealed class CompletedActivityHandler : LocalEventHandler
{
    protected override IReadOnlyCollection<string> Topics =>
    [
        ActivityTypes.ExerciseCompleted,
        ActivityTypes.LessonCompleted,
        ActivityTypes.SkillCompleted,
        ActivityTypes.DialogEvaluated,
    ];

    protected override async Task HandleAsync(EventEnvelope envelope, IServiceProvider scopedServices, CancellationToken cancellationToken)
    {
        var recorder = scopedServices.GetRequiredService<ActivityRecorder>();
        var handler = scopedServices.GetRequiredService<IGamificationEventHandler>();

        switch (envelope.Type)
        {
            case ActivityTypes.ExerciseCompleted:
                var exercise = Required<ExerciseCompletedEvent>();
                if (await RecordAsync(exercise.UserId, exercise.AttemptId.ToString()) is { } attemptId)
                {
                    await handler.HandleExerciseCompletedAsync(
                        exercise.UserId, exercise.ExerciseType, exercise.IsCorrect, attemptId, cancellationToken);
                }
                break;

            case ActivityTypes.LessonCompleted:
                var lesson = Required<LessonCompletedEvent>();
                if (await RecordAsync(lesson.UserId, lesson.LessonId.ToString()) is not null)
                {
                    await handler.HandleLessonCompletedAsync(lesson.UserId, cancellationToken);
                }
                break;

            case ActivityTypes.SkillCompleted:
                var skill = Required<SkillCompletedEvent>();
                if (await RecordAsync(skill.UserId, skill.SkillId.ToString()) is not null)
                {
                    await handler.HandleSkillCompletedAsync(skill.UserId, cancellationToken);
                }
                break;

            case ActivityTypes.DialogEvaluated:
                var dialog = Required<DialogEvaluatedEvent>();
                if (await RecordAsync(dialog.UserId, dialog.SessionId) is { } dialogId)
                {
                    await handler.HandleDialogEvaluatedAsync(dialog.UserId, dialog.XpEarned, dialogId, cancellationToken);
                }
                break;
        }

        Task<Guid?> RecordAsync(Guid userId, string subjectId)
            => recorder.RecordAsync(userId, envelope.Type, subjectId, cancellationToken);

        T Required<T>() where T : class => envelope.DataAs<T>()
            ?? throw new InvalidOperationException($"Missing payload for {envelope.Type}.");
    }
}
