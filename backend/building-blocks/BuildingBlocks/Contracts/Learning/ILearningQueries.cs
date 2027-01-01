namespace Sellevate.BuildingBlocks.Contracts.Learning;

/// <summary>Read-only learning context in the caller's tenant scope. No AI calls or writes.</summary>
public interface ILearningQueries
{
    Task<AssignmentPracticeInfo?> GetPracticeContextAsync(
        Guid userId,
        string modeKey,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SkillInfo>> GetSkillsAsync(CancellationToken cancellationToken = default);
}

public sealed record AssignmentPracticeInfo(
    Guid AssignmentId,
    string Title,
    string? Goal,
    string? PersonaName,
    string? PersonaPosition,
    string? PersonaPersonality,
    string? PersonaDifficulty);

public sealed record SkillInfo(Guid Id, string IconicName, string Title);
