namespace Sellevate.Organization.Features.DemoRequests.Services.Abstract;

/// <summary>Serialize provisioning of a single lead across hosts, including the invitation step.</summary>
internal interface IDemoRequestProvisioningLock
{
    Task<T> RunAsync<T>(Guid leadId, Func<Task<T>> provision, CancellationToken cancellationToken);
}
