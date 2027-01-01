using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.Identity.Infrastructure.Data;

namespace Sellevate.Identity.Eventing;

/// <summary>Keep the organization status used for issuing tokens in sync with the registry.</summary>
internal sealed class OrganizationReplicaHandler : LocalEventHandler
{
    protected override IReadOnlyCollection<string> Topics =>
    [
        BuildingBlocks.Eventing.Topics.OrganizationCreated,
        BuildingBlocks.Eventing.Topics.OrganizationUpdated,
        BuildingBlocks.Eventing.Topics.OrganizationSuspended
    ];

    /// <summary>
    /// Registry events identify the organization in the payload and can originate in platform scope.
    /// </summary>
    protected override bool RequiresOrganization => false;

    protected override Task HandleAsync(
        EventEnvelope envelope,
        IServiceProvider scopedServices,
        CancellationToken cancellationToken)
        => OrganizationReplicaProjector.ApplyAsync(
            envelope,
            scopedServices.GetRequiredService<IdentityDbContext>(),
            cancellationToken);
}
