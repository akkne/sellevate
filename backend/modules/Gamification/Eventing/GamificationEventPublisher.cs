using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;

namespace Sellevate.Gamification.Eventing;

internal sealed class GamificationEventPublisher(IModuleEvents events) : IGamificationEventPublisher
{
    public Task PublishExperiencePointsGrantedAsync(ExperiencePointsGrantedEvent payload, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        events.Raise(Topics.XpGranted, payload);
        return Task.CompletedTask;
    }

    public Task PublishAchievementUnlockedAsync(AchievementUnlockedEvent payload, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        events.Raise(Topics.AchievementUnlocked, payload);
        return Task.CompletedTask;
    }

    public Task PublishStreakMilestoneAsync(StreakMilestoneEvent payload, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        events.Raise(Topics.StreakMilestone, payload);
        return Task.CompletedTask;
    }

    public Task PublishDialogWeightsUpdatedAsync(GamificationDialogWeightsUpdatedEvent payload, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        events.Raise(Topics.GamificationDialogWeightsUpdated, payload);
        return Task.CompletedTask;
    }
}
