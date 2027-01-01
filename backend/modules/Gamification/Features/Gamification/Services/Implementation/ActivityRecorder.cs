using Microsoft.EntityFrameworkCore;
using Sellevate.Gamification.Features.Gamification.Models;
using Sellevate.Gamification.Infrastructure.Data;

namespace Sellevate.Gamification.Features.Gamification.Services.Implementation;

/// <summary>
/// A completion and all its awards share the transaction opened by Learning or the AI dialog handler.
/// Serialize by learner within an organization so simultaneous activities cannot overwrite counters
/// or both pay the same streak bonus. The unique index also guards the first completion across retries.
/// </summary>
internal sealed class ActivityRecorder(GamificationDbContext database)
{
    internal Guid? CurrentId { get; private set; }

    internal async Task<Guid?> RecordAsync(Guid userId, string kind, string subjectId, CancellationToken token)
    {
        if (userId == Guid.Empty || string.IsNullOrWhiteSpace(subjectId) || subjectId == Guid.Empty.ToString())
        {
            throw new InvalidOperationException("A completed activity requires a user and a stable subject ID.");
        }

        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Activities and rewards must share the originating transaction.");
        }

        var organizationId = database.RestrictToOrganization();
        var key = $"gamification:{organizationId:D}:{userId:D}";
        await database.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", token);

        var exists = await database.CompletedActivities.AnyAsync(activity =>
            activity.OrganizationId == organizationId && activity.UserId == userId &&
            activity.Kind == kind && activity.SubjectId == subjectId, token);
        if (exists)
        {
            return null;
        }

        var activity = new CompletedActivity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Kind = kind,
            SubjectId = subjectId,
            CompletedAt = DateTime.UtcNow,
        };
        database.CompletedActivities.Add(activity);
        await database.SaveChangesAsync(token);
        CurrentId = activity.Id;
        return activity.Id;
    }
}
