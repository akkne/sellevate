using MongoDB.Bson.Serialization.Attributes;

namespace Sellevate.Ai.Features.Dialog.Coaching;

/// <summary>A finding grounded in a verbatim excerpt of a manager turn. Indexes include both speakers and start at zero.</summary>
public sealed record CoachingPoint(
    [property: BsonElement("skill")] string Skill,
    [property: BsonElement("title")] string Title,
    [property: BsonElement("messageIndex")] int MessageIndex,
    [property: BsonElement("quote")] string Quote,
    [property: BsonElement("finding")] string Finding,
    [property: BsonElement("isStrength")] bool IsStrength);

/// <summary>One practice task relative to the completion date. The example is a future suggestion, never a transcript quote.</summary>
public sealed record TrainingPlanStep(
    [property: BsonElement("skill")] string Skill,
    [property: BsonElement("title")] string Title,
    [property: BsonElement("exercise")] string Exercise,
    [property: BsonElement("example")] string Example,
    [property: BsonElement("check")] string Check,
    [property: BsonElement("afterDays")] int AfterDays,
    [property: BsonElement("repeated")] bool Repeated);
