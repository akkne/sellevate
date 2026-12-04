namespace Sellevate.Identity.Features.PlatformAdmin.Models;

public sealed record PlatformTeamMemberDto(Guid UserId, Guid OrganizationId, string Role);
