using System.Text.Json.Serialization;
using MongoDB.Bson.Serialization.Attributes;
using Sellevate.Ai.Features.Dialog.Coaching;

namespace Sellevate.Ai.Features.Dialog.Models;

public sealed class DialogFeedback
{
    [BsonElement("summary")]
    public string Summary { get; set; } = null!;

    [BsonElement("teamSummary")]
    [BsonIgnoreIfNull]
    public string? TeamSummary { get; set; }

    [BsonElement("content")]
    public string Content { get; set; } = null!;

    /// <summary>Overall performance grade from 0 to 10 shown to the user.</summary>
    [BsonElement("score")]
    public int Score { get; set; }

    /// <summary>False when grading failed, true even for an explicit zero, null for older records.</summary>
    [BsonElement("scoreConfirmed")]
    [BsonIgnoreIfNull]
    public bool? ScoreConfirmed { get; set; }

    [BsonElement("scoreNote")]
    [BsonIgnoreIfNull]
    public string? ScoreNote { get; set; }

    [BsonElement("generatedAt")]
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;

    [BsonElement("evidence")]
    public CoachingPoint[] Evidence { get; set; } = [];

    [BsonElement("trainingPlan")]
    public TrainingPlanStep[] TrainingPlan { get; set; } = [];

    /// <summary>
    /// Saved atomically with a new grade and removed once the SQL work succeeds. Missing on legacy
    /// conversations, unconfirmed grades and completed deliveries, none of which should award XP again.
    /// </summary>
    [BsonElement("pendingEvaluation")]
    [BsonIgnoreIfNull]
    [JsonIgnore]
    public PendingDialogEvaluation? PendingEvaluation { get; set; }
}

public sealed record PendingDialogEvaluation(string ModeKey, int RawScore)
{
    [BsonElement("claimId")]
    [BsonIgnoreIfNull]
    public string? ClaimId { get; init; }

    [BsonElement("claimUntil")]
    [BsonIgnoreIfNull]
    public DateTime? ClaimUntil { get; init; }
}

/// <summary>Only the immutable data needed for applying a saved grade, without the transcript.</summary>
public sealed record ClaimedDialogEvaluation(
    Guid BundleId, Guid ModeId, string ModeKey, int Score, int RawScore, int XpEarned, DateTime EvaluatedAt);

internal sealed class DialogEvaluationPendingException(Exception? cause = null)
    : Exception("Оценка сохранена. Повторите завершение разговора, чтобы обновить прогресс.", cause);
