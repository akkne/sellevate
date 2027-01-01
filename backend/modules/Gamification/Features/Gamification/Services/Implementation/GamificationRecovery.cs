using Microsoft.EntityFrameworkCore;
using Sellevate.BuildingBlocks.Contracts.Gamification;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Gamification.Infrastructure.Data;

namespace Sellevate.Gamification.Features.Gamification.Services.Implementation;

/// <summary>Reads committed rewards linked to activities recorded after the database transfer.</summary>
internal sealed class GamificationRecovery(GamificationDbContext database, ITenantContext tenant) : IGamificationRecovery
{
    public async Task<GamificationRecoveryPage> ReadAsync(
        DateTime fromUtc, DateTime untilUtc, ActivityCursor? after = null, int take = 100,
        CancellationToken cancellationToken = default)
    {
        if (!tenant.IsSystem)
        {
            throw new UnauthorizedAccessException("Reward reconciliation requires a system scope.");
        }
        if (fromUtc.Kind != DateTimeKind.Utc || untilUtc.Kind != DateTimeKind.Utc
            || untilUtc <= fromUtc || untilUtc - fromUtc > TimeSpan.FromDays(1))
        {
            throw new ArgumentOutOfRangeException(nameof(fromUtc), "Use a bounded UTC window of at most 24 hours.");
        }
        if (take is < 1 or > 500)
        {
            throw new ArgumentOutOfRangeException(nameof(take));
        }

        var activities = database.CompletedActivities.IgnoreQueryFilters().AsNoTracking()
            .Where(activity => activity.CompletedAt >= fromUtc && activity.CompletedAt < untilUtc);
        if (after is not null)
        {
            if (after.CompletedAt.Kind != DateTimeKind.Utc || after.CompletedAt < fromUtc || after.CompletedAt >= untilUtc)
            {
                throw new ArgumentOutOfRangeException(nameof(after));
            }

            activities = activities.Where(activity => EF.Functions.GreaterThan(
                ValueTuple.Create(activity.CompletedAt, activity.Id),
                ValueTuple.Create(after.CompletedAt, after.ActivityId)));
        }

        var page = await activities.OrderBy(activity => activity.CompletedAt).ThenBy(activity => activity.Id)
            .Select(activity => new ActivityCursor(activity.CompletedAt, activity.Id))
            .Take(take + 1).ToListAsync(cancellationToken);
        if (page.Count == 0)
        {
            return new GamificationRecoveryPage([], [], [], null);
        }

        var ids = page.Take(take).Select(activity => activity.ActivityId).ToArray();
        var grants = await database.UserExperiencePointsRecords.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.ActivityId.HasValue && ids.Contains(row.ActivityId.Value))
            .OrderBy(row => row.EarnedAt).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);
        var achievements = await (
            from unlock in database.UserAchievements.IgnoreQueryFilters().AsNoTracking()
            join achievement in database.Achievements on unlock.AchievementId equals achievement.Id
            where unlock.ActivityId.HasValue && ids.Contains(unlock.ActivityId.Value)
            orderby unlock.UnlockedAt, unlock.Id
            select new RecoveredAchievement(unlock.OrganizationId, unlock.UserId, unlock.Id,
                achievement.Key, achievement.Title, unlock.UnlockedAt)
        ).ToListAsync(cancellationToken);

        return new GamificationRecoveryPage(
            grants.Select(row => new RecoveredGrant(row.OrganizationId, row.UserId, row.Id,
                row.Amount, row.Source, row.EarnedAt)).ToList(),
            achievements,
            grants.Where(row => row.StreakDate.HasValue && row.StreakDayCount.HasValue)
                .Select(row => new RecoveredMilestone(row.OrganizationId, row.UserId, row.StreakDayCount!.Value,
                    row.Amount, row.StreakDate!.Value, row.EarnedAt)).ToList(),
            page.Count > take ? page[take - 1] : null);
    }
}
