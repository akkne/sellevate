using Microsoft.EntityFrameworkCore;
using Sellevate.Identity.Features.Auth.Models;
using Sellevate.Identity.Features.Membership.Models;
using Sellevate.Identity.Infrastructure.Data;

namespace Sellevate.Identity.Features.Membership;

public sealed record DirectoryPerson(Guid UserId, string DisplayName, string? Nickname);

internal static class FriendDirectory
{
    internal static async Task<List<DirectoryPerson>> FindAsync(IdentityDbContext database, Guid scopeId,
        Guid callerId, string? query, Guid? targetId, CancellationToken cancellationToken)
    {
        var users = database.Users.AsNoTracking();
        var eligible = scopeId == callerId
            ? users.Where(user => user.Role == UserRole.User && !database.Memberships.Any(row =>
                row.UserId == user.Id && row.Status == MembershipStatus.Active))
            : users.Where(user => database.Memberships.Any(row => row.UserId == user.Id &&
                row.OrganizationId == scopeId && row.Status == MembershipStatus.Active));

        if (!await eligible.AnyAsync(user => user.Id == callerId, cancellationToken))
        {
            return [];
        }

        var peers = eligible.Where(user => user.Id != callerId);
        if (targetId.HasValue)
        {
            peers = peers.Where(user => user.Id == targetId);
        }
        else
        {
            var term = query?.Trim() ?? "";
            var handleOnly = term.StartsWith('@');
            term = term.TrimStart('@').ToLowerInvariant();
            if (term.Length < 2)
            {
                return [];
            }

            peers = peers.Where(user => (user.Nickname != null && user.Nickname.StartsWith(term)) ||
                (!handleOnly && (user.DisplayName.ToLower().Contains(term) || user.Email.ToLower().Contains(term))));
            return await peers.OrderByDescending(user => user.Nickname != null && user.Nickname == term)
                .ThenBy(user => user.DisplayName).ThenBy(user => user.Id).Take(20)
                .Select(user => new DirectoryPerson(user.Id, user.DisplayName, user.Nickname)).ToListAsync(cancellationToken);
        }

        return await peers.Select(user => new DirectoryPerson(user.Id, user.DisplayName, user.Nickname))
            .ToListAsync(cancellationToken);
    }
}
