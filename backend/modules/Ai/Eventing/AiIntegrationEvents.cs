namespace Sellevate.Ai.Eventing;

/// <summary>
/// AI applies a saved dialog evaluation to Learning and Gamification in one SQL transaction.
/// Learning compares the 0–10 feedback grade scaled to 0–100 against assignment thresholds.
/// Gamification uses the separately weighted XP result. Recovery may deliver the same session again.
/// </summary>
/// <param name="RawScore">XP before the configured multiplier.</param>
/// <param name="ModeKey">
/// The mode key matches the <c>dialog_scenario</c> item on the assignment.
/// </param>
/// <param name="QualityScore">The learner's grade normalized to 0–100 for Learning.</param>
/// <param name="EvaluatedAt">UTC time saved with the grade, even if it is applied later.</param>
public sealed record DialogEvaluatedEvent(
    Guid UserId,
    string SessionId,
    Guid BundleId,
    Guid ModeId,
    int RawScore,
    int XpEarned,
    string ModeKey,
    int QualityScore,
    DateTime? EvaluatedAt = null);

public sealed record GamificationDialogWeightsUpdatedEvent(
    int Confidence,
    int Structure,
    int Objection,
    int Goal,
    double Multiplier);

public sealed record UserRegisteredEvent(Guid UserId, string Email, string DisplayName, string? AvatarKey);

public sealed record UserUpdatedEvent(Guid UserId, string DisplayName, string? AvatarKey);

public sealed record UserDeletedEvent(Guid UserId);

/// <summary>
/// The AI projection handler reads this payload when Organization raises
/// <c>organization.profile.updated</c> in its save transaction.
/// </summary>
public sealed record OrganizationProfileUpdatedEvent(
    Guid OrganizationId,
    string? Product,
    string? Icp,
    string? Tone,
    string ObjectionsJson,
    string ScriptJson,
    string GlossaryJson,
    string BannedClaimsJson,
    DateTime UpdatedAt);
