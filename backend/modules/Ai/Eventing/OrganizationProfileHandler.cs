using Sellevate.Ai.Features.Organizations;
using Sellevate.Ai.Infrastructure.Data;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;

namespace Sellevate.Ai.Eventing;

internal sealed class OrganizationProfileHandler(ILogger<OrganizationProfileHandler> logger) : LocalEventHandler(logger)
{
    protected override IReadOnlyCollection<string> Topics =>
    [
        BuildingBlocks.Eventing.Topics.OrganizationProfileUpdated,
    ];

    protected override async Task HandleAsync(
        EventEnvelope envelope,
        IServiceProvider scopedServices,
        CancellationToken cancellationToken)
    {
        var payload = envelope.DataAs<OrganizationProfileUpdatedEvent>();
        if (payload is null)
        {
            return;
        }

        if (envelope.OrganizationId != payload.OrganizationId)
        {
            throw new InvalidOperationException("The profile does not belong to the event organization.");
        }

        var databaseContext = scopedServices.GetRequiredService<AiDbContext>();

        await using var tenantScope = await AiTenantTransactionScope.BeginWriteAsync(databaseContext, cancellationToken);

        var existing = await databaseContext.OrganizationProfileReplicas
            .FindAsync([payload.OrganizationId], cancellationToken);

        if (existing is null)
        {
            existing = new OrganizationProfileReplica { OrganizationId = payload.OrganizationId };
            databaseContext.OrganizationProfileReplicas.Add(existing);
        }

        existing.Product = payload.Product;
        existing.Icp = payload.Icp;
        existing.Tone = payload.Tone;

        existing.ObjectionsJson = Coalesce(payload.ObjectionsJson, "[]");
        existing.ScriptJson = Coalesce(payload.ScriptJson, "[]");
        existing.GlossaryJson = Coalesce(payload.GlossaryJson, "{}");
        existing.BannedClaimsJson = Coalesce(payload.BannedClaimsJson, "[]");
        existing.UpdatedAt = payload.UpdatedAt;

        await databaseContext.SaveChangesAsync(cancellationToken);
        await tenantScope.CommitAsync(cancellationToken);
    }

    private static string Coalesce(string? value, string fallback)
        => string.IsNullOrWhiteSpace(value) ? fallback : value;
}
