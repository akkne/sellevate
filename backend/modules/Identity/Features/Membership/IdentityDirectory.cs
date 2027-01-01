using Microsoft.EntityFrameworkCore;
using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Identity.Features.Membership.Models;
using Sellevate.Identity.Infrastructure.Data;

namespace Sellevate.Identity.Features.Membership;

internal sealed class IdentityDirectory(
    IModuleQueries<IdentityDbContext> queries,
    ITenantContext tenantContext) : IIdentityDirectory
{
    /// <summary>
    /// Memberships is shared by all tenants. Always restrict this read, even for platform admins.
    /// </summary>
    public async Task<IdentityRoster> GetRosterAsync(CancellationToken cancellationToken = default)
    {
        var organizationId = RequireOrganization();
        var active = await queries.ReadAsync(database => database.Memberships
            .AsNoTracking()
            .Where(membership => membership.OrganizationId == organizationId
                                 && membership.Status == MembershipStatus.Active)
            .Select(membership => new { membership.UserId, membership.Role })
            .OrderBy(membership => membership.UserId)
            .ToListAsync(cancellationToken), cancellationToken);

        var administrators = active
            .Where(membership => membership.Role is OrgRole.TenancyAdmin or OrgRole.TenancySuperAdmin)
            .Select(membership => membership.UserId)
            .ToArray();

        return new IdentityRoster(active.Select(membership => membership.UserId).ToArray(), administrators);
    }

    public async Task<IReadOnlyList<IdentityPerson>> FindFriendsAsync(
        Guid callerId,
        string? query,
        Guid? targetId,
        CancellationToken cancellationToken = default,
        bool personal = false,
        bool existingRequest = false)
    {
        var organizationId = RequireOrganization();
        return await queries.ReadAsync(database => FriendDirectory.FindAsync(
            database, organizationId, callerId, query, targetId, cancellationToken, personal, existingRequest),
            cancellationToken);
    }

    private Guid RequireOrganization()
        => tenantContext.OrganizationId is Guid id && id != Guid.Empty
            ? id
            : throw new InvalidOperationException("The identity directory requires an organization.");
}
