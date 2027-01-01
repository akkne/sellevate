using Microsoft.EntityFrameworkCore;
using Npgsql;
using Sellevate.Social.Common.Constants;
using Sellevate.Social.Eventing;
using Sellevate.Social.Features.Friends.Constants;
using Sellevate.Social.Features.Friends.Models;
using Sellevate.Social.Features.Friends.Services.Abstract;
using Sellevate.Social.Infrastructure.Data;

namespace Sellevate.Social.Features.Friends.Services.Implementation;

/// <summary>
/// Manages friendships within one storage partition. The workspace service combines participant-owned
/// results from the current organization and the personal partition.
///
/// <para>
/// Every method opens a <see cref="TenantTransactionScope"/> as its first statement. Without one,
/// <c>SET LOCAL app.organization_id</c> has nothing to apply to and RLS returns zero rows — which on
/// this screen is indistinguishable from having no friends yet.
/// </para>
///
/// Identity resolves nickname matches and verifies the caller and target share a directory.
/// </summary>
internal sealed class FriendService(
    SocialDbContext databaseContext,
    ISocialEventPublisher eventPublisher, IFriendDirectory directory) : IFriendService
{
    private const string UnknownDisplayName = "Пользователь";

    internal async Task<FriendshipStatus?> FindStatusAsync(Guid userId, Guid peerId, CancellationToken cancellationToken)
    {
        await using var scope = await TenantTransactionScope.BeginReadAsync(databaseContext, cancellationToken);
        return await databaseContext.Friendships.Where(row =>
                (row.RequesterId == userId && row.AddresseeId == peerId) || (row.RequesterId == peerId && row.AddresseeId == userId))
            .Select(row => (FriendshipStatus?)row.Status).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<List<FriendDto>> GetFriendsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        await using var scope = await TenantTransactionScope.BeginReadAsync(databaseContext, cancellationToken);

        var acceptedFriendships = await databaseContext.Friendships
            .Where(friendship =>
                friendship.Status == FriendshipStatus.Accepted &&
                (friendship.RequesterId == userId || friendship.AddresseeId == userId))
            .ToListAsync(cancellationToken);

        var friendUserIds = acceptedFriendships
            .Select(friendship => friendship.RequesterId == userId
                ? friendship.AddresseeId
                : friendship.RequesterId)
            .Distinct()
            .ToList();

        if (friendUserIds.Count == 0)
        {
            return [];
        }

        var names = await GetReplicaMapAsync(friendUserIds, cancellationToken);

        return friendUserIds
            .Select(friendId => new FriendDto(friendId, names.GetValueOrDefault(friendId, UnknownDisplayName),
                null, 0, 0, 0, AvatarUrls.For(friendId)))
            .OrderBy(friend => friend.DisplayName)
            .ToList();
    }

    public async Task<List<FriendRequestDto>> GetPendingRequestsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        await using var scope = await TenantTransactionScope.BeginReadAsync(databaseContext, cancellationToken);

        var pendingFriendships = await databaseContext.Friendships
            .Where(friendship =>
                friendship.Status == FriendshipStatus.Pending &&
                (friendship.RequesterId == userId || friendship.AddresseeId == userId))
            .ToListAsync(cancellationToken);

        var involvedUserIds = pendingFriendships
            .SelectMany(friendship => new[] { friendship.RequesterId, friendship.AddresseeId })
            .Where(identifier => identifier != userId)
            .Distinct()
            .ToList();

        var involvedReplicas = await GetReplicaMapAsync(involvedUserIds, cancellationToken);

        return pendingFriendships
            .Select(friendship =>
            {
                var isIncoming = friendship.AddresseeId == userId;
                var otherUserId = isIncoming ? friendship.RequesterId : friendship.AddresseeId;
                var otherDisplayName = involvedReplicas.GetValueOrDefault(otherUserId, UnknownDisplayName);

                return new FriendRequestDto(
                    friendship.Id,
                    otherUserId,
                    otherDisplayName,
                    null,
                    isIncoming ? FriendRequestDirections.Incoming : FriendRequestDirections.Outgoing,
                    friendship.CreatedAt);
            })
            .OrderByDescending(request => request.CreatedAt)
            .ToList();
    }

    /// <summary>
    /// Sends, or revives, a pending request between two people. A previously declined pair is reused
    /// rather than re-created, so declining does not block a later attempt, and the request is
    /// re-pointed at whoever is asking this time.
    ///
    /// <para>
    /// The insert is guarded because two people can ask each other at the same instant: the
    /// canonical-pair unique index rejects the reciprocal row, and that rejection means "a request
    /// already exists" rather than a failure worth surfacing.
    /// </para>
    /// </summary>
    public async Task<Friendship> SendFriendRequestAsync(
        Guid requesterId,
        Guid addresseeId,
        CancellationToken cancellationToken = default, string? nickname = null)
    {
        await using var scope = await TenantTransactionScope.BeginWriteAsync(databaseContext, cancellationToken);

        if (requesterId == addresseeId)
        {
            throw new InvalidOperationException(ErrorMessages.FriendRequestToSelf);
        }

        var matches = await directory.FindAsync(requesterId, nickname, addresseeId, cancellationToken);
        if (matches.Count == 0)
        {
            throw new KeyNotFoundException(ErrorMessages.FriendRequestTargetNotFound);
        }

        var existingFriendship = await databaseContext.Friendships
            .FirstOrDefaultAsync(friendship =>
                (friendship.RequesterId == requesterId && friendship.AddresseeId == addresseeId) ||
                (friendship.RequesterId == addresseeId && friendship.AddresseeId == requesterId),
                cancellationToken);

        if (existingFriendship is not null)
        {
            if (existingFriendship.Status == FriendshipStatus.Accepted)
            {
                throw new InvalidOperationException(ErrorMessages.FriendRequestAlreadyFriends);
            }

            if (existingFriendship.Status == FriendshipStatus.Pending)
            {
                throw new InvalidOperationException(ErrorMessages.FriendRequestAlreadyExists);
            }

            if (existingFriendship.Status == FriendshipStatus.Declined)
            {
                existingFriendship.RequesterId = requesterId;
                existingFriendship.AddresseeId = addresseeId;
                existingFriendship.Status = FriendshipStatus.Pending;
                existingFriendship.CreatedAt = FriendshipTimestamp();
                existingFriendship.AcceptedAt = null;
                await RaiseFriendRequestReceivedAsync(existingFriendship, cancellationToken);
                await databaseContext.SaveChangesAsync(cancellationToken);
                await scope.CommitAsync(cancellationToken);

                return existingFriendship;
            }
        }

        var friendship = new Friendship
        {
            Id = Guid.NewGuid(),
            RequesterId = requesterId,
            AddresseeId = addresseeId,
            Status = FriendshipStatus.Pending,
            CreatedAt = FriendshipTimestamp()
        };

        databaseContext.Friendships.Add(friendship);
        await RaiseFriendRequestReceivedAsync(friendship, cancellationToken);
        try
        {
            await databaseContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            throw new InvalidOperationException(
                ErrorMessages.FriendRequestAlreadyExists, exception);
        }

        await scope.CommitAsync(cancellationToken);

        return friendship;
    }

    public async Task AcceptFriendRequestAsync(
        Guid userId,
        Guid friendshipId,
        CancellationToken cancellationToken = default)
    {
        await using var scope = await TenantTransactionScope.BeginWriteAsync(databaseContext, cancellationToken);

        var friendship = await databaseContext.Friendships
            .FirstOrDefaultAsync(friendship => friendship.Id == friendshipId, cancellationToken)
            ?? throw new KeyNotFoundException(ErrorMessages.FriendRequestNotFound);

        if (friendship.AddresseeId != userId)
        {
            throw new InvalidOperationException(ErrorMessages.FriendRequestAcceptorMustBeAddressee);
        }

        if (friendship.Status != FriendshipStatus.Pending)
        {
            throw new InvalidOperationException(ErrorMessages.FriendRequestNotPending);
        }

        if ((await directory.FindAsync(userId, null, friendship.RequesterId, cancellationToken, existingRequest: true)).Count == 0)
        {
            throw new KeyNotFoundException(ErrorMessages.FriendRequestTargetNotFound);
        }

        friendship.Status = FriendshipStatus.Accepted;
        friendship.AcceptedAt = FriendshipTimestamp();
        await RaiseFriendRequestAcceptedAsync(friendship, cancellationToken);
        await databaseContext.SaveChangesAsync(cancellationToken);
        await scope.CommitAsync(cancellationToken);
    }

    public async Task DeclineFriendRequestAsync(
        Guid userId,
        Guid friendshipId,
        CancellationToken cancellationToken = default)
    {
        await using var scope = await TenantTransactionScope.BeginWriteAsync(databaseContext, cancellationToken);

        var friendship = await databaseContext.Friendships
            .FirstOrDefaultAsync(friendship => friendship.Id == friendshipId, cancellationToken)
            ?? throw new KeyNotFoundException(ErrorMessages.FriendRequestNotFound);

        if (friendship.AddresseeId != userId)
        {
            throw new InvalidOperationException(ErrorMessages.FriendRequestDeclinerMustBeAddressee);
        }

        if (friendship.Status != FriendshipStatus.Pending)
        {
            throw new InvalidOperationException(ErrorMessages.FriendRequestNotPending);
        }

        friendship.Status = FriendshipStatus.Declined;
        await databaseContext.SaveChangesAsync(cancellationToken);
        await scope.CommitAsync(cancellationToken);
    }

    /// <summary>
    /// Withdraws a request the caller sent. The row is hard-deleted rather than left as a declined
    /// tombstone — withdrawing returns the pair to "no request ever happened", so either party may
    /// start fresh afterwards. Declining is the opposite and keeps the row, which is what lets the
    /// requester revive it later.
    /// </summary>
    public async Task CancelFriendRequestAsync(
        Guid userId,
        Guid friendshipId,
        CancellationToken cancellationToken = default)
    {
        await using var scope = await TenantTransactionScope.BeginWriteAsync(databaseContext, cancellationToken);

        var friendship = await databaseContext.Friendships
            .FirstOrDefaultAsync(friendship => friendship.Id == friendshipId, cancellationToken)
            ?? throw new KeyNotFoundException(ErrorMessages.FriendRequestNotFound);

        if (friendship.RequesterId != userId)
        {
            throw new InvalidOperationException(ErrorMessages.FriendRequestCancellerMustBeRequester);
        }

        if (friendship.Status != FriendshipStatus.Pending)
        {
            throw new InvalidOperationException(ErrorMessages.FriendRequestNotPending);
        }

        databaseContext.Friendships.Remove(friendship);
        await databaseContext.SaveChangesAsync(cancellationToken);
        await scope.CommitAsync(cancellationToken);
    }

    public async Task RemoveFriendAsync(
        Guid userId,
        Guid friendUserId,
        CancellationToken cancellationToken = default)
    {
        await using var scope = await TenantTransactionScope.BeginWriteAsync(databaseContext, cancellationToken);

        var friendship = await databaseContext.Friendships
            .FirstOrDefaultAsync(friendship =>
                friendship.Status == FriendshipStatus.Accepted &&
                ((friendship.RequesterId == userId && friendship.AddresseeId == friendUserId) ||
                 (friendship.RequesterId == friendUserId && friendship.AddresseeId == userId)),
                cancellationToken)
            ?? throw new KeyNotFoundException(ErrorMessages.FriendshipNotFound);

        databaseContext.Friendships.Remove(friendship);
        await databaseContext.SaveChangesAsync(cancellationToken);
        await scope.CommitAsync(cancellationToken);
    }

    public async Task<List<UserSearchResultDto>> SearchUsersAsync(
        Guid currentUserId,
        string query,
        CancellationToken cancellationToken = default)
    {
        await using var scope = await TenantTransactionScope.BeginReadAsync(databaseContext, cancellationToken);

        if (string.IsNullOrWhiteSpace(query) || query.Length < FriendSearchConstants.MinimumQueryLength)
        {
            return [];
        }

        var matchingReplicas = await directory.FindAsync(currentUserId, query, null, cancellationToken);

        if (matchingReplicas.Count == 0)
        {
            return [];
        }

        var matchingUserIds = matchingReplicas.Select(replica => replica.UserId).ToList();

        var existingFriendships = await databaseContext.Friendships
            .Where(friendship =>
                (friendship.RequesterId == currentUserId && matchingUserIds.Contains(friendship.AddresseeId)) ||
                (matchingUserIds.Contains(friendship.RequesterId) && friendship.AddresseeId == currentUserId))
            .ToListAsync(cancellationToken);

        return matchingReplicas
            .Select(replica =>
            {
                var friendship = existingFriendships.FirstOrDefault(friendship =>
                    (friendship.RequesterId == currentUserId && friendship.AddresseeId == replica.UserId) ||
                    (friendship.RequesterId == replica.UserId && friendship.AddresseeId == currentUserId));

                var friendshipStatus = ResolveFriendshipStatus(friendship, currentUserId);

                return new UserSearchResultDto(
                    replica.UserId,
                    replica.DisplayName,
                    null,
                    friendshipStatus,
                    AvatarUrls.For(replica.UserId),
                    friendship?.Id,
                    replica.Nickname);
            })
            .ToList();
    }

    public async Task<PublicProfileDto> GetPublicProfileAsync(
        Guid viewerUserId,
        Guid targetUserId,
        CancellationToken cancellationToken = default)
    {
        await using var scope = await TenantTransactionScope.BeginReadAsync(databaseContext, cancellationToken);

        var targetReplica = await databaseContext.UserReplicas
            .FirstOrDefaultAsync(replica => replica.UserId == targetUserId, cancellationToken)
            ?? throw new KeyNotFoundException(ErrorMessages.UserNotFound);

        var existingFriendship = await databaseContext.Friendships
            .FirstOrDefaultAsync(friendship =>
                (friendship.RequesterId == viewerUserId && friendship.AddresseeId == targetUserId) ||
                (friendship.RequesterId == targetUserId && friendship.AddresseeId == viewerUserId),
                cancellationToken);

        var friendshipStatus = viewerUserId == targetUserId
            ? FriendshipStatusValues.None
            : ResolveFriendshipStatus(existingFriendship, viewerUserId);

        return new PublicProfileDto(
            targetReplica.UserId,
            targetReplica.DisplayName,
            null,
            0,
            0,
            0,
            0.0,
            friendshipStatus,
            AvatarUrls.For(targetReplica.UserId),
            viewerUserId == targetUserId ? null : existingFriendship?.Id);
    }

    public async Task<List<FriendLeaderboardEntryDto>> GetFriendLeaderboardAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        await using var scope = await TenantTransactionScope.BeginReadAsync(databaseContext, cancellationToken);

        var friendUserIds = await GetAcceptedFriendUserIdsAsync(userId, cancellationToken);
        var allParticipantIds = friendUserIds.Append(userId).Distinct().ToList();

        var participantReplicas = await GetReplicaMapAsync(allParticipantIds, cancellationToken);

        return allParticipantIds
            .Select((participantId, index) => new FriendLeaderboardEntryDto(
                participantId,
                participantReplicas.GetValueOrDefault(participantId, UnknownDisplayName),
                0,
                index + 1,
                participantId == userId,
                AvatarUrls.For(participantId)))
            .ToList();
    }

    public Task<List<FriendActivityDto>> GetFriendActivityFeedAsync(
        Guid userId,
        int limit = 20,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new List<FriendActivityDto>());

    private async Task<List<Guid>> GetAcceptedFriendUserIdsAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var acceptedFriendships = await databaseContext.Friendships
            .Where(friendship =>
                friendship.Status == FriendshipStatus.Accepted &&
                (friendship.RequesterId == userId || friendship.AddresseeId == userId))
            .ToListAsync(cancellationToken);

        return acceptedFriendships
            .Select(friendship => friendship.RequesterId == userId
                ? friendship.AddresseeId
                : friendship.RequesterId)
            .Distinct()
            .ToList();
    }

    private async Task<Dictionary<Guid, string>> GetReplicaMapAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken)
    {
        if (userIds.Count == 0)
        {
            return [];
        }

        return await databaseContext.UserReplicas
            .Where(replica => userIds.Contains(replica.UserId))
            .ToDictionaryAsync(replica => replica.UserId, replica => replica.DisplayName, cancellationToken);
    }

    /// <summary>
    /// Notification uses the transition time in its delivery key. PostgreSQL stores microseconds,
    /// so the initial event and a later read of this row must use that same precision.
    /// </summary>
    private static DateTime FriendshipTimestamp()
    {
        var now = DateTime.UtcNow;
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
    }

    private async Task RaiseFriendRequestReceivedAsync(
        Friendship friendship,
        CancellationToken cancellationToken)
    {
        var requesterDisplayName = await ResolveDisplayNameAsync(friendship.RequesterId, cancellationToken);

        eventPublisher.RaiseFriendRequestReceived(
            new FriendRequestReceivedEvent(
                friendship.AddresseeId,
                requesterDisplayName,
                friendship.RequesterId,
                friendship.Id,
                friendship.CreatedAt));
    }

    private async Task RaiseFriendRequestAcceptedAsync(
        Friendship friendship,
        CancellationToken cancellationToken)
    {
        var addresseeDisplayName = await ResolveDisplayNameAsync(friendship.AddresseeId, cancellationToken);

        eventPublisher.RaiseFriendRequestAccepted(
            new FriendRequestAcceptedEvent(
                friendship.RequesterId,
                addresseeDisplayName,
                friendship.AddresseeId,
                friendship.Id,
                friendship.AcceptedAt));
    }

    private async Task<string> ResolveDisplayNameAsync(Guid userId, CancellationToken cancellationToken)
    {
        var displayName = await databaseContext.UserReplicas
            .Where(replica => replica.UserId == userId)
            .Select(replica => replica.DisplayName)
            .FirstOrDefaultAsync(cancellationToken);

        return string.IsNullOrWhiteSpace(displayName) ? UnknownDisplayName : displayName;
    }

    private static string ResolveFriendshipStatus(Friendship? friendship, Guid currentUserId)
    {
        if (friendship is null)
        {
            return FriendshipStatusValues.None;
        }

        return friendship.Status switch
        {
            FriendshipStatus.Accepted => FriendshipStatusValues.Friends,
            FriendshipStatus.Pending when friendship.RequesterId == currentUserId => FriendshipStatusValues.PendingOutgoing,
            FriendshipStatus.Pending => FriendshipStatusValues.PendingIncoming,
            _ => FriendshipStatusValues.None
        };
    }

    /// <summary>
    /// Distinguishes "somebody got there first" from every other write failure, so the caller can
    /// answer with the same message it would have given had it seen the existing row.
    /// </summary>
    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        };
}
