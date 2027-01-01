using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Social.Features.Friends.Services.Abstract;

namespace Sellevate.Social.Infrastructure.Identity;

/// <summary>Identity validates visibility using the signed organization, even for personal friendships.</summary>
internal sealed class FriendDirectoryAdapter(
    IIdentityDirectory directory,
    ITenantContext identity,
    [FromKeyedServices(PersonalFriendScopeAttribute.StorageKey)] ITenantContext storage) : IFriendDirectory
{
    public async Task<List<DirectoryPerson>> FindAsync(
        Guid callerId, string? query, Guid? targetId, CancellationToken cancellationToken, bool existingRequest = false)
    {
        if (identity.OrganizationId is null)
        {
            return [];
        }

        var personal = storage.OrganizationId == PersonalFriendScopeAttribute.PartitionId;
        var people = await directory.FindFriendsAsync(callerId, query, targetId, cancellationToken, personal, existingRequest);
        return people.Select(person => new DirectoryPerson(person.UserId, person.DisplayName, person.Nickname)).ToList();
    }
}
