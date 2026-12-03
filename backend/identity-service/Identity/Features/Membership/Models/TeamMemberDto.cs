namespace Sellevate.Identity.Features.Membership.Models;

public sealed record TeamMemberDto(Guid UserId, string DisplayName, bool IsLeader);
