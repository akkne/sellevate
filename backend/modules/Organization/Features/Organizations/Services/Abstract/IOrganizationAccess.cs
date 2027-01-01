namespace Sellevate.Organization.Features.Organizations.Services.Abstract;

/// <summary>Require the same signed identity and access policy even when called inside the monolith.</summary>
public interface IOrganizationAccess
{
    Task RequireAsync(string policy, Guid? actorUserId = null, Guid? organizationId = null);
}
