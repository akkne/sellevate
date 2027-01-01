using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;

namespace Sellevate.BuildingBlocks.Tests;

internal sealed class TestEventHandler(
    string type,
    Func<EventEnvelope, IServiceProvider, CancellationToken, Task> invoke,
    bool afterCommit = false,
    bool requiresOrganization = true) : LocalEventHandler
{
    protected override IReadOnlyCollection<string> Topics { get; } = [type];

    protected override bool RequiresOrganization => requiresOrganization;

    protected override bool AfterCommit => afterCommit;

    protected override Task HandleAsync(EventEnvelope envelope, IServiceProvider scopedServices, CancellationToken cancellationToken)
        => invoke(envelope, scopedServices, cancellationToken);
}
