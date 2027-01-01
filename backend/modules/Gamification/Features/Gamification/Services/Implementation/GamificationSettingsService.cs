using Microsoft.EntityFrameworkCore;
using Sellevate.Gamification.Eventing;
using Sellevate.Gamification.Features.Admin.Models;
using Sellevate.Gamification.Features.Gamification.Models;
using Sellevate.Gamification.Features.Gamification.Services.Abstract;
using Sellevate.Gamification.Infrastructure.Data;

namespace Sellevate.Gamification.Features.Gamification.Services.Implementation;

/// <summary>
/// Resolves gamification tuning from the installation-wide configuration tables, falling back to
/// built-in defaults where an administrator has configured nothing.
///
/// <para>
/// The streak-milestone fallback applies only while the <c>StreakMilestones</c> table is <em>empty</em>.
/// Once an administrator has defined any milestone, the table is authoritative and a day count absent
/// from it earns nothing — otherwise deleting the built-in seven-day milestone would silently restore
/// it from code.
/// </para>
/// </summary>
internal sealed class GamificationSettingsService(
    GamificationDbContext databaseContext,
    IGamificationEventPublisher eventPublisher) : IGamificationSettingsService
{
    /// <summary>Keeps SQL writes and updates to AI's cached weights in order on the single API replica.</summary>
    private static readonly SemaphoreSlim SettingsUpdates = new(1, 1);

    private const int DefaultExerciseBaseExperiencePoints = 10;

    private static readonly IReadOnlyDictionary<int, int> DefaultStreakMilestones =
        new Dictionary<int, int> { [7] = 50, [30] = 200 };

    public async Task<GamificationSettings> GetSettingsAsync(CancellationToken cancellationToken = default)
        => await databaseContext.GamificationSettings.AsNoTracking()
            .OrderBy(row => row.Id).FirstOrDefaultAsync(cancellationToken) ?? new GamificationSettings();

    public async Task<GamificationSettings> UpdateSettingsAsync(
        UpdateGamificationSettingsRequestDto request, CancellationToken cancellationToken = default)
    {
        if (databaseContext.Database.CurrentTransaction is not null)
        {
            throw new InvalidOperationException("The settings update must own its transaction through post-commit delivery.");
        }

        await SettingsUpdates.WaitAsync(cancellationToken);
        try
        {
            return await SaveSettingsAsync(request, cancellationToken);
        }
        finally
        {
            SettingsUpdates.Release();
        }
    }

    /// <summary>Detaches the row after every attempt so retries in this scope read committed values.</summary>
    private async Task<GamificationSettings> SaveSettingsAsync(
        UpdateGamificationSettingsRequestDto request, CancellationToken cancellationToken)
    {
        var settings = await databaseContext.GamificationSettings
            .OrderBy(row => row.Id).FirstOrDefaultAsync(cancellationToken);
        if (settings is null)
        {
            settings = new GamificationSettings();
            databaseContext.GamificationSettings.Add(settings);
        }

        try
        {
            settings.DailyXpGoal = request.DailyXpGoal;
            settings.WeeklyXpGoal = request.WeeklyXpGoal;
            settings.DialogXpMultiplier = request.DialogXpMultiplier;
            settings.DialogWeightConfidence = request.DialogWeightConfidence;
            settings.DialogWeightStructure = request.DialogWeightStructure;
            settings.DialogWeightObjection = request.DialogWeightObjection;
            settings.DialogWeightGoal = request.DialogWeightGoal;

            await eventPublisher.PublishDialogWeightsUpdatedAsync(
                GamificationDialogWeightsUpdatedEvent.From(settings), cancellationToken);
            await databaseContext.SaveChangesAsync(cancellationToken);
            return settings;
        }
        finally
        {
            databaseContext.Entry(settings).State = EntityState.Detached;
        }
    }

    public async Task<int> GetExerciseBaseExperiencePointsAsync(string exerciseType, CancellationToken cancellationToken = default)
    {
        await using var tenantScope = await TenantTransactionScope.BeginReadAsync(databaseContext, cancellationToken);
        var reward = await databaseContext.ExerciseTypeRewards
            .AsNoTracking()
            .FirstOrDefaultAsync(record => record.ExerciseType == exerciseType, cancellationToken);

        return reward?.BaseXpReward ?? DefaultExerciseBaseExperiencePoints;
    }

    public async Task<int> GetStreakBonusExperiencePointsAsync(int streakDayCount, CancellationToken cancellationToken = default)
    {
        await using var tenantScope = await TenantTransactionScope.BeginReadAsync(databaseContext, cancellationToken);
        var milestones = await databaseContext.StreakMilestones
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        if (milestones.Count > 0)
        {
            return milestones.FirstOrDefault(milestone => milestone.DayCount == streakDayCount)?.XpReward ?? 0;
        }

        return DefaultStreakMilestones.GetValueOrDefault(streakDayCount, 0);
    }
}
