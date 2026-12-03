using Microsoft.EntityFrameworkCore;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Identity.Features.Membership.Models;
using Sellevate.Identity.Infrastructure.Data;

namespace Sellevate.Identity.Features.Membership;

/// <summary>Reads the active team only for an active member of the requested tenant.</summary>
public sealed class TeamDirectory(IdentityDbContext databaseContext, ITenantContext tenantContext)
{
    public async Task<IReadOnlyList<TeamMemberDto>?> ReadAsync(Guid viewerId, CancellationToken cancellationToken)
    {
        if (tenantContext.OrganizationId is not Guid organizationId)
        {
            return null;
        }

        var members = databaseContext.Memberships.Where(member =>
            member.OrganizationId == organizationId && member.Status == MembershipStatus.Active);
        var directory = await members
            .Where(member => members.Any(viewer => viewer.UserId == viewerId))
            .Join(databaseContext.Users, member => member.UserId, user => user.Id,
                (member, user) => new TeamMemberDto(user.Id, user.DisplayName,
                    member.Role == OrgRole.TenancyAdmin || member.Role == OrgRole.TenancySuperAdmin))
            .ToListAsync(cancellationToken);

        return directory.Count == 0 ? null : directory.OrderBy(member => member.DisplayName).ToList();
    }
}
