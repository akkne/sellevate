using Microsoft.EntityFrameworkCore;
using Sellevate.Identity.Features.Auth.Models;
using Sellevate.Identity.Features.Membership.Models;
using Sellevate.Identity.Infrastructure.Data;

namespace Sellevate.Identity.Features.Membership;

public sealed record DirectoryPerson(Guid UserId, string DisplayName, string? Nickname);

internal static class FriendDirectory
{
    internal static async Task<List<DirectoryPerson>> FindAsync(IdentityDbContext database, Guid scopeId,
        Guid callerId, string? query, Guid? targetId, CancellationToken cancellationToken,
        bool personal = false, bool existingRequest = false)
    {
        var users = database.Users.AsNoTracking();
        var eligible = scopeId == callerId
            ? users.Where(user => user.Role == UserRole.User && !database.Memberships.Any(row =>
                row.UserId == user.Id && row.Status == MembershipStatus.Active))
            : users.Where(user => database.Memberships.Any(row => row.UserId == user.Id &&
                row.OrganizationId == scopeId && row.Status == MembershipStatus.Active));

        if (!await eligible.AnyAsync(user => user.Id == callerId && (!personal || user.Role == UserRole.User), cancellationToken))
        {
            return [];
        }

        var input = query?.Trim() ?? "";
        var handleOnly = input.StartsWith('@');
        var term = (handleOnly ? input[1..] : input).ToLowerInvariant();
        if (!targetId.HasValue && term.Length < 2)
        {
            return [];
        }

        var peers = eligible;
        if (personal)
        {
            var personalRoster = scopeId == callerId;
            var exactHandle = handleOnly && term.Length >= 2;
            var verifyPending = existingRequest && targetId.HasValue;
            peers = users.Where(user => user.Role == UserRole.User &&
                (verifyPending || (exactHandle && user.Nickname == term) ||
                 (personalRoster && !database.Memberships.Any(row => row.UserId == user.Id && row.Status == MembershipStatus.Active))));
        }

        peers = peers.Where(user => user.Id != callerId);
        if (targetId.HasValue)
        {
            peers = peers.Where(user => user.Id == targetId);
        }
        else
        {
            peers = peers.Where(user => (user.Nickname != null && user.Nickname.StartsWith(term)) ||
                (!handleOnly && (user.DisplayName.ToLower().Contains(term) || user.Email.ToLower().Contains(term))));
        }

        return await peers.OrderByDescending(user => user.Nickname != null && user.Nickname == term)
            .ThenBy(user => user.DisplayName).ThenBy(user => user.Id).Take(20)
            .Select(user => new DirectoryPerson(user.Id, user.DisplayName, user.Nickname)).ToListAsync(cancellationToken);
    }
}
