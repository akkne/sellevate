namespace Sellevate.Ai.Infrastructure.Learning;

internal sealed class AiLearningLookupOptions
{
    public const string SectionName = "AiLearningLookup";

    public int TimeoutSeconds { get; init; } = 5;
    public int SkillCatalogCacheMinutes { get; init; } = 5;

    public CancellationTokenSource CreateDeadline(CancellationToken cancellationToken)
    {
        var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(TimeoutSeconds, 1, 30)));
        return deadline;
    }
}
