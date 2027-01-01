using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Ai.Eventing;

internal sealed class DialogEventPublisher(
    IEventPublisher eventPublisher,
    ITenantContext tenantContext) : IDialogEventPublisher
{
    public Task PublishEvaluatedAsync(DialogEvaluatedEvent payload, CancellationToken cancellationToken = default) =>
        eventPublisher.PublishAsync(
            Topics.DialogEvaluated, payload,
            organizationId: RequireOrganizationId(), cancellationToken: cancellationToken);

    /// <summary>
    /// Reject an unscoped evaluation before Learning or Gamification can write to SQL.
    /// </summary>
    private Guid RequireOrganizationId()
        => tenantContext.OrganizationId
           ?? throw new InvalidOperationException("Organization context is not set.");
}
