using MongoDB.Bson.Serialization.Attributes;

namespace Sellevate.Ai.Features.Dialog.Models;

/// <summary>
/// A user-authored role-play brief for the custom-scenario mode: free text describing who the AI
/// should play and what the conversation is about.
/// </summary>
/// <remarks>
/// The text is arbitrary user input and is treated as hostile on two axes. It only reaches a
/// session after <see cref="Services.Abstract.IScenarioValidationService"/> applies the account’s
/// topic policy, and it only reaches a model prompt through
/// <see cref="Helpers.CustomScenarioPromptBuilder"/>, which fences it as data rather than
/// instructions — the same pattern company/persona context already uses.
/// </remarks>
public sealed class CustomScenarioContext
{
    [BsonElement("scenario")]
    public string Scenario { get; set; } = null!;

    /// <summary>A server-owned case, mutually exclusive with a free-form scenario.</summary>
    [BsonIgnore]
    public string? ScenarioId { get; init; }

    /// <summary>Optional catalog character. Only valid for a library scenario.</summary>
    [BsonIgnore]
    public string? PersonaId { get; init; }

    /// <summary>Requested level for individual practice. An assignment can override it.</summary>
    [BsonIgnore]
    public string? Difficulty { get; init; }
}
