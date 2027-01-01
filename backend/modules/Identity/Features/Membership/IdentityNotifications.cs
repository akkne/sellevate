using Microsoft.EntityFrameworkCore;
using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Identity.Features.Membership.Models;
using Sellevate.Identity.Features.Organizations.Models;
using Sellevate.Identity.Infrastructure.Data;

namespace Sellevate.Identity.Features.Membership;

/// <summary>Revalidates the recipient against the source of truth immediately before sending mail.</summary>
internal sealed class IdentityNotifications(
    IdentityDbContext database,
    ITenantContext tenant,
    IMonolithActivation activation) : IIdentityNotifications
{
    public Task<NotificationContact?> FindAsync(
        Guid userId, Guid organizationId, CancellationToken cancellationToken = default)
    {
        RequireSystem();
        if (userId == Guid.Empty || organizationId == Guid.Empty)
        {
            throw new ArgumentException("The recipient and organization are required.");
        }

        var users = database.Users.AsNoTracking().Where(user => user.Id == userId);
        if (organizationId != userId)
        {
            users = users.Where(user =>
                database.Memberships.Any(member => member.UserId == user.Id
                    && member.OrganizationId == organizationId && member.Status == MembershipStatus.Active)
                && database.OrganizationReplicas.Any(organization => organization.OrganizationId == organizationId
                    && organization.Status == OrganizationReplicaStatus.Active));
        }

        return users.Select(user => new NotificationContact(user.Id, user.Email, user.DisplayName))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<NotificationContact>> RegisteredAsync(
        DateTime fromUtc, DateTime untilUtc, Guid? after, int take, CancellationToken cancellationToken = default)
    {
        RequireSystem();
        if (fromUtc.Kind != DateTimeKind.Utc || untilUtc.Kind != DateTimeKind.Utc
            || untilUtc <= fromUtc || untilUtc - fromUtc > TimeSpan.FromDays(1) || take is < 1 or > 500)
        {
            throw new ArgumentOutOfRangeException(nameof(fromUtc), "Use a UTC window of at most 24 hours and a page of 1–500 users.");
        }

        var since = fromUtc > activation.SinceUtc ? fromUtc : activation.SinceUtc;
        var users = database.Users.AsNoTracking().Where(user => user.CreatedAt >= since && user.CreatedAt < untilUtc);
        if (after is { } cursor)
        {
            users = users.Where(user => user.Id.CompareTo(cursor) > 0);
        }

        return await users.OrderBy(user => user.Id).Take(take)
            .Select(user => new NotificationContact(user.Id, user.Email, user.DisplayName))
            .ToListAsync(cancellationToken);
    }

    private void RequireSystem()
    {
        if (!tenant.IsSystem)
        {
            throw new UnauthorizedAccessException("Notification contacts require a system scope.");
        }
    }
}
