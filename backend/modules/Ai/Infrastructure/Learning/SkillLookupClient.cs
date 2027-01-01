using Microsoft.Extensions.Options;
using Sellevate.BuildingBlocks.Contracts.Learning;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Ai.Infrastructure.Learning;

internal sealed class SkillLookupClient(
    ILearningQueries learning,
    IOptions<AiLearningLookupOptions> options,
    SkillCatalogCache cache,
    ITenantContext tenant,
    ILogger<SkillLookupClient> logger) : ISkillLookupClient
{
    private static readonly IReadOnlyDictionary<Guid, SkillSummary> Empty = new Dictionary<Guid, SkillSummary>();

    public async Task<IReadOnlyDictionary<Guid, SkillSummary>> GetSkillSummariesAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var isPlatformWide = tenant.IsPlatformWide;
        var organizationId = tenant.OrganizationId;
        if (cache.TryGet(isPlatformWide, organizationId, out var cached))
        {
            return cached;
        }

        try
        {
            using var deadline = options.Value.CreateDeadline(cancellationToken);
            var skills = await learning.GetSkillsAsync(deadline.Token);
            var catalog = skills
                .Where(skill => skill.Id != Guid.Empty)
                .ToDictionary(skill => skill.Id, skill => new SkillSummary(skill.IconicName, skill.Title));

            cache.Set(isPlatformWide, organizationId, catalog);
            return catalog;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "The skill catalog could not be read. Dialog bundles render without a skill label.");
            return Empty;
        }
    }
}
