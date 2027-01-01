namespace Sellevate.Ai.Features.Dialog.Models;

/// <summary>
/// A graded conversation in the team list, without its transcript. The client
/// uses <see cref="AdminDialogSessionSummaryDto.UserId"/> to match the row to a team member.
/// </summary>
public sealed record AdminDialogSessionSummaryDto(
    string Id,
    Guid UserId,
    Guid BundleId,
    Guid ModeId,
    string? ModeKey,
    string? ModeTitle,
    string Status,
    int MessageCount,
    int? Score,
    string? FeedbackSummary,
    Guid? AssignmentId,
    DateTime CreatedAt,
    DateTime? CompletedAt);

/// <summary>
/// Full transcript and grade. Learning stores quotes against a session ID and
/// explicit message indexes so reviewers can distinguish repeated sentences.
/// </summary>
public sealed record AdminDialogTranscriptDto(
    string Id,
    Guid UserId,
    Guid BundleId,
    Guid ModeId,
    string? ModeKey,
    string? ModeTitle,
    string Status,
    int? Score,
    DialogFeedbackDto? Feedback,
    string? TeamSummary,
    Guid? AssignmentId,
    DateTime CreatedAt,
    DateTime? CompletedAt,
    IReadOnlyList<AdminDialogTranscriptMessageDto> Messages);

/// <summary>Phase 40.25. One line of a transcript, with the index a quote refers to it by.</summary>
public sealed record AdminDialogTranscriptMessageDto(
    int Index,
    string Role,
    string Content,
    DateTime Timestamp);
