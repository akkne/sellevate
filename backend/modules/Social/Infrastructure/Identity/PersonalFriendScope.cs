using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Social.Common.Extensions;

namespace Sellevate.Social.Infrastructure.Identity;

/// <summary>Enables personal storage only on authenticated, participant-scoped friendship and chat endpoints.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
internal sealed class PersonalFriendScopeAttribute : Attribute
{
    internal const string StorageKey = "social";
    internal static readonly Guid PartitionId = new("00000000-0000-8000-8000-000000000001");

    internal static bool AllowsPersonal(HttpContext? request, TenantContext identityScope) =>
        request?.GetEndpoint()?.Metadata.GetMetadata<PersonalFriendScopeAttribute>() is not null &&
        request.User.Identity?.IsAuthenticated == true && !identityScope.IsPlatformWide &&
        request.User.TryResolveUserId(out _) &&
        Guid.TryParse(request.User.FindFirst("org_id")?.Value, out var signedScope) &&
        signedScope == identityScope.OrganizationId;

    internal static ITenantContext Resolve(HttpContext? request, TenantContext identityScope, bool usePersonal = false)
    {
        if (!AllowsPersonal(request, identityScope) ||
            (!usePersonal && (!request!.User.TryResolveUserId(out var userId) || identityScope.OrganizationId != userId)))
        {
            return identityScope;
        }

        var socialScope = new TenantContext();
        socialScope.SetOrganization(PartitionId);
        return socialScope;
    }
}
