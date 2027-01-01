namespace Sellevate.Gamification.Features.Gamification.Services.Abstract;

/// <summary>
/// Append a grant to the XP ledger. A non-null source ID permits one grant per activity.
/// For streak bonuses, persist the awarded day count and the date in the configured time zone.
/// </summary>
public interface IExperiencePointsGrantService
{
    Task GrantAsync(Guid userId, int amount, string source, DateTime? earnedAt = null, Guid? sourceEventId = null,
        int? streakDayCount = null, DateOnly? streakDate = null, CancellationToken cancellationToken = default);
}
