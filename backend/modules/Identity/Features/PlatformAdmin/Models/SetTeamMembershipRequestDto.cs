using System.ComponentModel.DataAnnotations;

namespace Sellevate.Identity.Features.PlatformAdmin.Models;

public sealed record SetTeamMembershipRequestDto(Guid OrganizationId, [Required] string Role);
