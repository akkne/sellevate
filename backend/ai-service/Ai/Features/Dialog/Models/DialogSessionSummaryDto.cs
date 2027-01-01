namespace Sellevate.Ai.Features.Dialog.Models;

/// <summary>Project only learner history fields. No transcript, customer state, or coaching text.</summary>
public sealed record DialogHistoryEntry(
    string Id,
    Guid BundleId,
    Guid ModeId,
    DialogSessionStatus Status,
    int MessageCount,
    int XpEarned,
    DateTime CreatedAt,
    DateTime? CompletedAt,
    string? ScenarioTitle,
    string? Industry,
    string? PracticeFocus);

public sealed class DialogSessionSummaryDto
{
    public string Id { get; set; } = null!;
    public Guid BundleId { get; set; }
    public Guid ModeId { get; set; }
    public string ModeTitle { get; set; } = null!;
    public string BundleTitle { get; set; } = null!;
    public string Status { get; set; } = null!;
    public string? PracticeFocus { get; set; }
    public int MessageCount { get; set; }
    public int XpEarned { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    public static DialogSessionSummaryDto FromEntry(DialogHistoryEntry session, string bundleTitle, string modeTitle) => new()
    {
        Id = session.Id,
        BundleId = session.BundleId,
        ModeId = session.ModeId,
        ModeTitle = session.ScenarioTitle ?? modeTitle,
        PracticeFocus = session.PracticeFocus,
        BundleTitle = session.Industry ?? bundleTitle,
        Status = session.Status.ToString().ToLowerInvariant(),
        MessageCount = session.MessageCount,
        XpEarned = session.XpEarned,
        CreatedAt = session.CreatedAt,
        CompletedAt = session.CompletedAt
    };
}
