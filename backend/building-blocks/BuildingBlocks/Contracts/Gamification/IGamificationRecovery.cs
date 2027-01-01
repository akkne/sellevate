namespace Sellevate.BuildingBlocks.Contracts.Gamification;

/// <summary>
/// System-only, read-only reconciliation of rewards issued by this application. Imported rows have
/// no activity link and are excluded. Read a fixed UTC window [fromUtc, untilUtc) of at most 24 hours.
/// Pass the returned Next cursor unchanged with the same window, stopping at null even if the last
/// activity page has no rewards. A page contains up to 500 activities, each with zero or more awards.
/// Overlap recent windows to include late commits and deduplicate by GrantId, UserAchievementId or
/// (OrganizationId, UserId, AchievedOn, DayCount). The reader never sends messages or grants XP.
/// </summary>
public interface IGamificationRecovery
{
    Task<GamificationRecoveryPage> ReadAsync(
        DateTime fromUtc, DateTime untilUtc, ActivityCursor? after = null, int take = 100,
        CancellationToken cancellationToken = default);
}

public sealed record ActivityCursor(DateTime CompletedAt, Guid ActivityId);

public sealed record GamificationRecoveryPage(
    IReadOnlyList<RecoveredGrant> Grants,
    IReadOnlyList<RecoveredAchievement> Achievements,
    IReadOnlyList<RecoveredMilestone> Milestones,
    ActivityCursor? Next);

public sealed record RecoveredGrant(
    Guid OrganizationId, Guid UserId, Guid GrantId, int Amount, string Source, DateTime EarnedAt);

public sealed record RecoveredAchievement(
    Guid OrganizationId, Guid UserId, Guid UserAchievementId, string AchievementKey, string Title, DateTime UnlockedAt);

public sealed record RecoveredMilestone(
    Guid OrganizationId, Guid UserId, int DayCount, int BonusXp, DateOnly AchievedOn, DateTime EarnedAt);
