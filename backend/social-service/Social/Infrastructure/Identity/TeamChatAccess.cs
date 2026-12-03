using Sellevate.BuildingBlocks.Identity;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Social.Features.Chat.Services.Abstract;

namespace Sellevate.Social.Infrastructure.Identity;

/// <summary>Identity owns active membership and leadership in the organization on the request.</summary>
internal sealed class TeamChatAccess(HttpClient client, ITenantContext tenantContext) : ITeamChatAccess
{
    public async Task<bool> CanContactAsync(Guid callerId, Guid colleagueId, CancellationToken cancellationToken)
    {
        if (callerId == colleagueId || tenantContext.OrganizationId is not Guid organizationId)
        {
            return false;
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, "internal/memberships/active");
        request.Headers.Add(IdentityHeaders.OrganizationId, organizationId.ToString());
        using var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var roster = await response.Content.ReadFromJsonAsync<Roster>(cancellationToken);
        return roster is { UserIds: not null, AdministratorUserIds: not null }
            && roster.UserIds.Contains(callerId) && roster.UserIds.Contains(colleagueId)
            && (roster.AdministratorUserIds.Contains(callerId) || roster.AdministratorUserIds.Contains(colleagueId));
    }

    private sealed record Roster(Guid[]? UserIds, Guid[]? AdministratorUserIds);
}
