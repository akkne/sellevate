namespace Sellevate.Learning.Features.Assignments.Models;

/// <summary>Issued homework and the recipient's own result, including after the assignment closes.</summary>
public sealed record MyAssignmentSummaryDto(
    string Title,
    string? Goal,
    string AssignmentStatus,
    string ProgressStatus,
    DateTime? OpensAt,
    int AttemptCount,
    int? BestScore);
