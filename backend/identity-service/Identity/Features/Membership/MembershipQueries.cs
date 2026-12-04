using Microsoft.EntityFrameworkCore;
using Sellevate.Identity.Features.Membership.Models;
using Sellevate.Identity.Infrastructure.Data;

namespace Sellevate.Identity.Features.Membership;

internal static class MembershipQueries
{
    internal static Task<Models.Membership?> GetActiveMembershipAsync(this IdentityDbContext database,
        Guid userId, CancellationToken cancellationToken)
        => database.Memberships.AsNoTracking()
            .Where(member => member.UserId == userId && member.Status == MembershipStatus.Active)
            .OrderBy(member => member.JoinedAt).ThenBy(member => member.OrganizationId)
            .FirstOrDefaultAsync(cancellationToken);
}
