namespace Sellevate.Ai.Infrastructure.Learning;

/// <summary>Resolves the skill names used in dialog bundles. A failed lookup omits labels for this response.</summary>
public interface ISkillLookupClient
{
    Task<IReadOnlyDictionary<Guid, SkillSummary>> GetSkillSummariesAsync(
        CancellationToken cancellationToken = default);
}
