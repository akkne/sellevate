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
}
