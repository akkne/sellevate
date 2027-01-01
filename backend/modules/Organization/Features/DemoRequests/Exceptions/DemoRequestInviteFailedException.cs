namespace Sellevate.Organization.Features.DemoRequests.Exceptions;

/// <summary>
/// Identity could not issue or recover an administrator invitation. The committed organization
/// remains linked to the lead, so a client receiving HTTP 503 can safely retry provisioning.
/// </summary>
public sealed class DemoRequestInviteFailedException(Guid organizationId) : Exception(
    $"Could not bootstrap an administrator for organization '{organizationId}'.")
{
    public Guid OrganizationId { get; } = organizationId;
}
