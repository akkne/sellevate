using Sellevate.Ai.Features.Dialog.Models;

namespace Sellevate.Ai.Features.Dialog.Services.Abstract;

/// <summary>
/// Owns access to <c>dialog_sessions</c>. MongoDB has no PostgreSQL row-level
/// policies, so AI enforces organization scope on every operation. Validated
/// platform staff can read across organizations. Writes always require an explicit
/// organization. See docs/operations/tenancy.md.
/// </summary>
public interface IDialogSessionRepository
{
    /// <summary>Inserts a session, stamping it with the current organization.</summary>
    Task InsertAsync(DialogSession session, CancellationToken cancellationToken = default);

    Task<DialogSession?> FindForUserAsync(string sessionId, Guid userId, CancellationToken cancellationToken = default);

    Task<List<DialogHistoryEntry>> ListForUserAsync(Guid userId, CancellationToken cancellationToken = default);

    Task AppendMessagesAsync(
        string sessionId,
        Guid userId,
        IReadOnlyCollection<DialogMessage> messages,
        int expectedMessageCount,
        CancellationToken cancellationToken = default);

    /// <summary>Marks a session abandoned with zero XP — the "no user messages to evaluate" path.</summary>
    Task AbandonAsync(string sessionId, Guid userId, int expectedMessageCount, CancellationToken cancellationToken = default);

    /// <summary>One skill per recent completed attempt. No transcript or other user's data.</summary>
    Task<IReadOnlyList<string>> RecentSkillsAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Completion can mutate progress, so even platform staff must name the owning tenant.</summary>
    Task<DialogSession?> FindForCompletionAsync(string sessionId, Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Only the request that commits this transcript may choose the grade and reward.</summary>
    Task<bool> TryCompleteAsync(
        string sessionId,
        Guid userId,
        DialogFeedback feedback,
        int experiencePointsEarned,
        int expectedMessageCount,
        CancellationToken cancellationToken = default);

    /// <summary>A bounded, exclusive lease on an already completed grade belonging to this user.</summary>
    Task<ClaimedDialogEvaluation?> TryClaimEvaluationAsync(string sessionId, Guid userId, string claimId,
        CancellationToken cancellationToken = default);

    Task<bool> MarkEvaluationAppliedAsync(string sessionId, Guid userId, string claimId,
        CancellationToken cancellationToken = default);

    Task ReleaseEvaluationClaimAsync(string sessionId, Guid userId, string claimId,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteForUserAsync(string sessionId, Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Adds voice seconds to a session. Returns <c>false</c> when no session matched.</summary>
    Task<bool> IncrementVoiceSecondsAsync(
        string sessionId,
        Guid userId,
        int seconds,
        CancellationToken cancellationToken = default);

    Task<int> SumVoiceSecondsForUserAsync(Guid userId, DateTime since, CancellationToken cancellationToken = default);

    /// <summary>
    /// Per-user voice totals for the admin screen — for the current organization only, never the
    /// whole installation. A platform superadmin reaches another organization's numbers the same
    /// way they reach anything else: by impersonating into it (40.9).
    /// </summary>
    Task<List<DialogSessionVoiceUsage>> AggregateVoiceUsageAsync(
        DateTime dayStart,
        DateTime monthStart,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns graded conversations visible to the caller, newest first. Learning
    /// keeps the assignment and quote references in PostgreSQL. The transcript
    /// stays behind this repository's MongoDB visibility checks.
    /// </summary>
    /// <param name="userId">One manager, or <see langword="null"/> for the whole team.</param>
    /// <param name="modeId">One scenario, or <see langword="null"/> for all of them.</param>
    /// <param name="maximumScore">
    /// Upper bound, inclusive, on the 0–10 grade the learner was shown — the filter that turns "all
    /// our conversations" into "the ones that went badly", which is the only list worth a meeting.
    /// </param>
    /// <param name="limit">Page size; clamped by the implementation.</param>
    Task<List<DialogSession>> ListGradedForOrganizationAsync(
        Guid? userId,
        Guid? modeId,
        int? maximumScore,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Phase 40.25. One conversation of the current organization in full, whoever held it — the
    /// transcript the РОП selects a fragment out of. Unlike <see cref="FindForUserAsync"/> this is
    /// not scoped to one learner, because the administrator reading it is by definition not the
    /// person who held the conversation.
    /// </summary>
    Task<DialogSession?> FindForOrganizationAsync(
        string sessionId,
        CancellationToken cancellationToken = default);
}

/// <summary>One user's aggregated voice usage inside the current organization.</summary>
public sealed record DialogSessionVoiceUsage(
    Guid UserId,
    int TotalSeconds,
    int SessionCount,
    DateTime LastCallAt,
    int DailyUsedSeconds,
    int MonthlyUsedSeconds);
