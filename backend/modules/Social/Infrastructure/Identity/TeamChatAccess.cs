using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Social.Features.Chat.Services.Abstract;

namespace Sellevate.Social.Infrastructure.Identity;

/// <summary>Only two current members of the signed organization, at least one a leader, may start a team chat.</summary>
internal sealed class TeamChatAccess(IIdentityDirectory directory, ITenantContext tenantContext) : ITeamChatAccess
{
    public async Task<bool> CanContactAsync(Guid callerId, Guid colleagueId, CancellationToken cancellationToken)
    {
        if (callerId == colleagueId || tenantContext.OrganizationId is null)
        {
            return false;
        }

        var roster = await directory.GetRosterAsync(cancellationToken);
        return roster.MemberIds.Contains(callerId) && roster.MemberIds.Contains(colleagueId)
            && (roster.AdministratorIds.Contains(callerId) || roster.AdministratorIds.Contains(colleagueId));
    }
}
