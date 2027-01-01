using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.Learning.Features.Content.Models;
using Sellevate.Learning.Infrastructure.Data;

namespace Sellevate.Learning.Eventing;

internal sealed class OrganizationProfileHandler : LocalEventHandler
{
    private const string EmptyJsonArray = "[]";
    private const string EmptyJsonObject = "{}";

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
        if (payload is null || payload.OrganizationId != envelope.OrganizationId)
        {
            throw new InvalidOperationException("The profile owner must match the current organization.");
        }

        var databaseContext = scopedServices.GetRequiredService<LearningDbContext>();

        await using var tenantScope = await TenantTransactionScope.BeginWriteAsync(databaseContext, cancellationToken);

        var existing = await databaseContext.OrganizationProfileReplicas
            .FindAsync([payload.OrganizationId], cancellationToken);

        if (existing is not null && existing.UpdatedAt > payload.UpdatedAt)
        {
            return;
        }

        if (existing is null)
        {
            existing = new OrganizationProfileReplica { OrganizationId = payload.OrganizationId };
            databaseContext.OrganizationProfileReplicas.Add(existing);
        }

        existing.Product = payload.Product;
        existing.Icp = payload.Icp;
        existing.Tone = payload.Tone;
        existing.ObjectionsJson = CoalesceToDocumentDefault(payload.ObjectionsJson, EmptyJsonArray);
        existing.ScriptJson = CoalesceToDocumentDefault(payload.ScriptJson, EmptyJsonArray);
        existing.GlossaryJson = CoalesceToDocumentDefault(payload.GlossaryJson, EmptyJsonObject);
        existing.BannedClaimsJson = CoalesceToDocumentDefault(payload.BannedClaimsJson, EmptyJsonArray);
        existing.UpdatedAt = payload.UpdatedAt;

        await databaseContext.SaveChangesAsync(cancellationToken);
        await tenantScope.CommitAsync(cancellationToken);
    }

    private static string CoalesceToDocumentDefault(string? value, string fallback)
=> string.IsNullOrWhiteSpace(value) ? fallback : value;
}
