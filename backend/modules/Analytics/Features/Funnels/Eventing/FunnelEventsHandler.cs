using Sellevate.Analytics.Features.Funnels.Services.Abstract;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;

namespace Sellevate.Analytics.Features.Funnels.Eventing;

/// <summary>Operational counters are updated only after the originating SQL transaction commits.</summary>
internal sealed class FunnelEventsHandler : LocalEventHandler
{
    protected override IReadOnlyCollection<string> Topics =>
    [
        BuildingBlocks.Eventing.Topics.UserRegistered,
        BuildingBlocks.Eventing.Topics.ExerciseCompleted,
        BuildingBlocks.Eventing.Topics.XpGranted,
        BuildingBlocks.Eventing.Topics.AssignmentIssued,
        BuildingBlocks.Eventing.Topics.AssignmentProgressChanged,
    ];

    /// <summary>Registration can be global. Counters aggregate across all tenants.</summary>
    protected override bool RequiresOrganization => false;
    protected override bool AfterCommit => true;

    protected override Task HandleAsync(
        EventEnvelope envelope, IServiceProvider scopedServices, CancellationToken cancellationToken)
        => scopedServices.GetRequiredService<IFunnelEventRecorder>().RecordAsync(envelope, cancellationToken);
}
