using Sellevate.Ai.Features.Dialog.Models;

namespace Sellevate.Ai.Infrastructure.Learning;

/// <summary>Resolves the current assignment and persona. Missing assignments and lookup failures allow ordinary practice.</summary>
public interface IAssignmentPracticeContextClient
{
    Task<AssignmentPracticeContext?> GetPracticeContextAsync(
        Guid userId,
        string dialogModeKey,
        CancellationToken cancellationToken = default);
}
