using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Sellevate.Ai.Infrastructure.Learning;

/// <summary>Skill visibility depends on the caller's organization and platform privileges.
/// The global catalog available to unaffiliated users must never contain a staff member's entries.</summary>
internal sealed class SkillCatalogCache : IDisposable
{
    private const string CacheKeyPrefix = "skill-catalog:";
    private const string PlatformWideCacheKey = CacheKeyPrefix + "platform";

    private static readonly IReadOnlyDictionary<Guid, SkillSummary> EmptyCatalog =
        new Dictionary<Guid, SkillSummary>();

    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly TimeSpan _entryLifetime;

    public SkillCatalogCache(IOptions<AiLearningLookupOptions> configurationOptions)
    {
        _entryLifetime = TimeSpan.FromMinutes(configurationOptions.Value.SkillCatalogCacheMinutes);
    }

    private static string CacheKeyFor(bool isPlatformWide, Guid? organizationId) =>
        (isPlatformWide ? PlatformWideCacheKey + ":" : CacheKeyPrefix) + (organizationId?.ToString() ?? "global");

    public bool TryGet(bool isPlatformWide, Guid? organizationId, out IReadOnlyDictionary<Guid, SkillSummary> catalog)
    {
        var cacheKey = CacheKeyFor(isPlatformWide, organizationId);
        if (_cache.TryGetValue(cacheKey, out IReadOnlyDictionary<Guid, SkillSummary>? cached) && cached is not null)
        {
            catalog = cached;
            return true;
        }

        catalog = EmptyCatalog;
        return false;
    }

    /// <summary>Never caches the empty fallback — a transient lookup failure should not
    /// pin every dialog bundle to "no skill label" for the rest of the entry's lifetime.</summary>
    public void Set(bool isPlatformWide, Guid? organizationId, IReadOnlyDictionary<Guid, SkillSummary> catalog)
    {
        if (catalog.Count == 0 || _entryLifetime <= TimeSpan.Zero)
        {
            return;
        }

        _cache.Set(CacheKeyFor(isPlatformWide, organizationId), catalog, _entryLifetime);
    }

    public void Dispose() => _cache.Dispose();
}
