using Sellevate.Social.Common.Constants;
using Sellevate.Social.Features.Friends.Constants;
using Sellevate.Social.Features.Friends.Models;
using Sellevate.Social.Features.Friends.Services.Abstract;
using Sellevate.Social.Infrastructure.Identity;

namespace Sellevate.Social.Features.Friends.Services.Implementation;

internal sealed class WorkspaceFriendService(FriendService current, PersonalWorkspace workspace) : IFriendService
{
    private FriendService Personal => workspace.Get<FriendService>();

    public async Task<List<FriendDto>> GetFriendsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var friends = await current.GetFriendsAsync(userId, cancellationToken);
        if (!workspace.Available)
        {
            return friends;
        }

        friends.AddRange(await Personal.GetFriendsAsync(userId, cancellationToken));
        return friends.DistinctBy(friend => friend.UserId).OrderBy(friend => friend.DisplayName).ToList();
    }

    public async Task<List<FriendRequestDto>> GetPendingRequestsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var requests = await current.GetPendingRequestsAsync(userId, cancellationToken);
        if (workspace.Available)
        {
            requests.AddRange(await Personal.GetPendingRequestsAsync(userId, cancellationToken));
        }

        return requests.OrderByDescending(request => request.CreatedAt).ToList();
    }

    public async Task<List<UserSearchResultDto>> SearchUsersAsync(Guid currentUserId, string query, CancellationToken cancellationToken)
    {
        var matches = await current.SearchUsersAsync(currentUserId, query, cancellationToken);
        var term = query.Trim();
        if (!workspace.Available || !term.StartsWith('@'))
        {
            return matches;
        }

        matches.AddRange(await Personal.SearchUsersAsync(currentUserId, query, cancellationToken));
        return matches.OrderByDescending(person => string.Equals(person.Nickname, term[1..], StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(person => person.FriendshipStatus != FriendshipStatusValues.None)
            .DistinctBy(person => person.UserId).Take(20).ToList();
    }

    public async Task<Friendship> SendFriendRequestAsync(Guid requesterId, Guid addresseeId, CancellationToken cancellationToken,
        string? nickname = null)
    {
        if (workspace.Available)
        {
            var status = await Personal.FindStatusAsync(requesterId, addresseeId, cancellationToken);
            if (status == FriendshipStatus.Accepted || status == FriendshipStatus.Pending)
            {
                throw new InvalidOperationException(status == FriendshipStatus.Accepted
                    ? ErrorMessages.FriendRequestAlreadyFriends : ErrorMessages.FriendRequestAlreadyExists);
            }
        }

        try
        {
            return await current.SendFriendRequestAsync(requesterId, addresseeId, cancellationToken, nickname);
        }
        catch (KeyNotFoundException exception) when (exception.Message == ErrorMessages.FriendRequestTargetNotFound &&
            workspace.Available && nickname?.Trim().StartsWith('@') == true)
        {
            return await Personal.SendFriendRequestAsync(requesterId, addresseeId, cancellationToken, nickname);
        }
    }

    public Task AcceptFriendRequestAsync(Guid userId, Guid friendshipId, CancellationToken cancellationToken) =>
        UpdateAsync(service => service.AcceptFriendRequestAsync(userId, friendshipId, cancellationToken), ErrorMessages.FriendRequestNotFound);

    public Task DeclineFriendRequestAsync(Guid userId, Guid friendshipId, CancellationToken cancellationToken) =>
        UpdateAsync(service => service.DeclineFriendRequestAsync(userId, friendshipId, cancellationToken), ErrorMessages.FriendRequestNotFound);

    public Task CancelFriendRequestAsync(Guid userId, Guid friendshipId, CancellationToken cancellationToken) =>
        UpdateAsync(service => service.CancelFriendRequestAsync(userId, friendshipId, cancellationToken), ErrorMessages.FriendRequestNotFound);

    public Task RemoveFriendAsync(Guid userId, Guid friendUserId, CancellationToken cancellationToken) =>
        UpdateAsync(service => service.RemoveFriendAsync(userId, friendUserId, cancellationToken), ErrorMessages.FriendshipNotFound);

    private async Task UpdateAsync(Func<FriendService, Task> update, string missing)
    {
        try
        {
            await update(current);
        }
        catch (KeyNotFoundException exception) when (exception.Message == missing && workspace.Available)
        {
            await update(Personal);
        }
    }

    public async Task<PublicProfileDto> GetPublicProfileAsync(Guid viewerUserId, Guid targetUserId, CancellationToken cancellationToken)
    {
        var profile = await current.GetPublicProfileAsync(viewerUserId, targetUserId, cancellationToken);
        return workspace.Available && profile.FriendshipStatus == FriendshipStatusValues.None
            ? await Personal.GetPublicProfileAsync(viewerUserId, targetUserId, cancellationToken) : profile;
    }

    public Task<List<FriendLeaderboardEntryDto>> GetFriendLeaderboardAsync(Guid userId, CancellationToken cancellationToken) =>
        current.GetFriendLeaderboardAsync(userId, cancellationToken);

    public Task<List<FriendActivityDto>> GetFriendActivityFeedAsync(Guid userId, int limit, CancellationToken cancellationToken) =>
        current.GetFriendActivityFeedAsync(userId, limit, cancellationToken);
}
