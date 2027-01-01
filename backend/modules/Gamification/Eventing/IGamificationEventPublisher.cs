namespace Sellevate.Gamification.Eventing;

/// <summary>Raise local events before SaveChangesAsync. External handlers run only after commit.</summary>
public interface IGamificationEventPublisher
{
    Task PublishExperiencePointsGrantedAsync(ExperiencePointsGrantedEvent payload, CancellationToken cancellationToken = default);

    Task PublishAchievementUnlockedAsync(AchievementUnlockedEvent payload, CancellationToken cancellationToken = default);

    Task PublishStreakMilestoneAsync(StreakMilestoneEvent payload, CancellationToken cancellationToken = default);

    Task PublishDialogWeightsUpdatedAsync(GamificationDialogWeightsUpdatedEvent payload, CancellationToken cancellationToken = default);
}
