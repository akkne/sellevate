using Microsoft.EntityFrameworkCore;
using Npgsql;
using Sellevate.Gamification.Eventing;
using Sellevate.Gamification.Features.Gamification.Models;
using Sellevate.Gamification.Features.Gamification.Services.Abstract;
using Sellevate.Gamification.Infrastructure.Data;

namespace Sellevate.Gamification.Features.Gamification.Services.Implementation;

/// <summary>Append a single grant and raise its effects in the same transaction as the activity.</summary>
internal sealed class ExperiencePointsGrantService(
    GamificationDbContext databaseContext,
    IGamificationEventPublisher eventPublisher,
    ActivityRecorder activityRecorder,
    ILogger<ExperiencePointsGrantService> logger) : IExperiencePointsGrantService
{
    public async Task GrantAsync(
        Guid userId,
        int amount,
        string source,
        DateTime? earnedAt = null,
        Guid? sourceEventId = null,
        int? streakDayCount = null,
        DateOnly? streakDate = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        if (amount == 0)
        {
            return;
        }

        if (sourceEventId.HasValue)
        {
            bool alreadyGranted;
            await using (await TenantTransactionScope.BeginReadAsync(databaseContext, cancellationToken))
            {
                alreadyGranted = await databaseContext.UserExperiencePointsRecords
                    .AnyAsync(record => record.SourceEventId == sourceEventId, cancellationToken);
            }

            if (alreadyGranted)
            {
                logger.LogInformation(
                    "Skipping duplicate XP grant for event {SourceEventId} (user {UserId})", sourceEventId, userId);
                return;
            }
        }

        var grantId = Guid.NewGuid();
        databaseContext.UserExperiencePointsRecords.Add(new UserExperiencePointsRecord
        {
            Id = grantId,
            UserId = userId,
            Amount = amount,
            Source = source,
            EarnedAt = earnedAt ?? DateTime.UtcNow,
            SourceEventId = sourceEventId,
            ActivityId = activityRecorder.CurrentId,
            StreakDate = streakDate,
            StreakDayCount = streakDayCount,
        });

        await eventPublisher.PublishExperiencePointsGrantedAsync(
            new ExperiencePointsGrantedEvent(userId, amount, source, grantId), cancellationToken);

        try
        {
            await databaseContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (sourceEventId.HasValue && exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_UserXpRecords_SourceEventId" })
        {
            var failedEntry = databaseContext.ChangeTracker.Entries<UserExperiencePointsRecord>()
                .FirstOrDefault(entry => entry.Entity.SourceEventId == sourceEventId);
            if (failedEntry is not null)
            {
                failedEntry.State = EntityState.Detached;
            }

            logger.LogInformation(
                "Concurrent duplicate XP grant detected for event {SourceEventId} (user {UserId}), ignoring", sourceEventId, userId);
            return;
        }

        logger.LogInformation(
            "Granted {Amount} XP to user {UserId} from {Source}", amount, userId, source);
    }
}
