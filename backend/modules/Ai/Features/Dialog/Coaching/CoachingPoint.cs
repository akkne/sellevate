using MongoDB.Bson.Serialization.Attributes;

namespace Sellevate.Ai.Features.Dialog.Coaching;

/// <summary>A finding grounded in a verbatim excerpt of a manager turn. Indexes include both speakers and start at zero.</summary>
public sealed record CoachingPoint(
    [property: BsonElement("skill")] string Skill,
    [property: BsonElement("title")] string Title,
    [property: BsonElement("messageIndex")] int MessageIndex,
    [property: BsonElement("quote")] string Quote,
    [property: BsonElement("finding")] string Finding,
    [property: BsonElement("isStrength")] bool IsStrength,
    [property: BsonElement("replyIndex"), BsonIgnoreIfNull] int? ReplyIndex = null,
    [property: BsonElement("replyQuote"), BsonIgnoreIfNull] string? ReplyQuote = null);

/// <summary>One practice task relative to the completion date. The example is a future suggestion, never a transcript quote.</summary>
public sealed record TrainingPlanStep(
    [property: BsonElement("skill")] string Skill,
    [property: BsonElement("title")] string Title,
    [property: BsonElement("exercise")] string Exercise,
    [property: BsonElement("example")] string Example,
    [property: BsonElement("check")] string Check,
    [property: BsonElement("afterDays")] int AfterDays,
    [property: BsonElement("repeated")] bool Repeated,
    [property: BsonElement("practiceScenario"), BsonIgnoreIfNull] PracticeScenario? PracticeScenario = null);

/// <summary>Public reference only. The learner explicitly opens the brief and chooses how to practise.</summary>
public sealed record PracticeScenario(
    [property: BsonElement("scenarioId")] string ScenarioId,
    [property: BsonElement("title")] string Title);
