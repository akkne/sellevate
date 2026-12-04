using Sellevate.BuildingBlocks.Identity;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Social.Features.Friends.Services.Abstract;

namespace Sellevate.Social.Infrastructure.Identity;

internal sealed class FriendDirectoryClient(HttpClient client, TenantContext identityScope) : IFriendDirectory
{
    public async Task<List<DirectoryPerson>> FindAsync(Guid callerId, string? query, Guid? targetId, CancellationToken cancellationToken)
    {
        if (identityScope.OrganizationId is not Guid scopeId)
        {
            return [];
        }

        var filter = targetId.HasValue ? $"targetId={targetId}" : $"query={Uri.EscapeDataString(query ?? "")}";
        using var request = new HttpRequestMessage(HttpMethod.Get, $"internal/memberships/friend-directory?callerId={callerId}&{filter}");
        request.Headers.Add(IdentityHeaders.OrganizationId, scopeId.ToString());
        using var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<List<DirectoryPerson>>(cancellationToken) ?? [];
    }
}
