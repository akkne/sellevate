using System.Security.Claims;
using Sellevate.BuildingBlocks.Identity;

namespace Sellevate.Identity.Infrastructure;

/// <summary>Log only the typed account identifier, even if an external subject claim contains an address.</summary>
internal static class IdentityLogFields
{
    internal static Guid? ActorId(ClaimsPrincipal principal)
        => Guid.TryParse(IdentityHeaders.ResolveUserId(principal), out var id) ? id : null;
}
