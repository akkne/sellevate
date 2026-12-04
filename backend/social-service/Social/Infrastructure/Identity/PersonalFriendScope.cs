using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Social.Common.Extensions;

namespace Sellevate.Social.Infrastructure.Identity;

/// <summary>Standalone learners share a partition only on participant-scoped friendship and chat endpoints.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
internal sealed class PersonalFriendScopeAttribute : Attribute
{
    internal static readonly Guid PartitionId = new("00000000-0000-8000-8000-000000000001");

    internal static ITenantContext Resolve(HttpContext? request, TenantContext identityScope)
    {
        if (request?.GetEndpoint()?.Metadata.GetMetadata<PersonalFriendScopeAttribute>() is null ||
            request.User.Identity?.IsAuthenticated != true || identityScope.IsPlatformWide ||
            !request.User.TryResolveUserId(out var userId) || identityScope.OrganizationId != userId ||
            !Guid.TryParse(request.User.FindFirst("org_id")?.Value, out var signedScope) || signedScope != userId)
        {
            return identityScope;
        }

        var socialScope = new TenantContext();
        socialScope.SetOrganization(PartitionId);
        return socialScope;
    }
}
