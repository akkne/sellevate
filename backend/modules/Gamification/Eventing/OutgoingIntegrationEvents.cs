using Sellevate.Gamification.Features.Gamification.Models;

namespace Sellevate.Gamification.Eventing;

public sealed record ExperiencePointsGrantedEvent(Guid UserId, int Amount, string Source, Guid GrantId = default);

public sealed record AchievementUnlockedEvent(Guid UserId, string AchievementKey, string Title, Guid UserAchievementId = default);

public sealed record StreakMilestoneEvent(Guid UserId, int DayCount, int BonusXp, DateOnly AchievedOn = default);

public sealed record GamificationDialogWeightsUpdatedEvent(
    int Confidence,
    int Structure,
    int Objection,
    int Goal,
    double Multiplier)
{
    internal static GamificationDialogWeightsUpdatedEvent From(GamificationSettings settings)
        => new(settings.DialogWeightConfidence, settings.DialogWeightStructure, settings.DialogWeightObjection,
            settings.DialogWeightGoal, settings.DialogXpMultiplier);
}
