namespace Sellevate.Ai.Features.Dialog.Models;

/// <summary>Public negotiation brief. Private constraints and the character stay on the session.</summary>
public sealed record BuyerScenarioDto(string Id, string Industry, string Title, string Brief, string Goal);

/// <summary>Public descriptions and speech samples. The examples never become model instructions.</summary>
public sealed record BuyerPersonaDto(
    string Id,
    string Title,
    string Focus,
    string Description,
    IReadOnlyList<string> Examples,
    IReadOnlyList<string> ScenarioIds);

public sealed record BuyerPersonaSelectionDto(string Id, string Title);

/// <summary>Channel availability and cases for the active training mode.</summary>
public sealed record BuyerLibraryDto(Guid BundleId, Guid ModeId, bool VoiceEnabled,
    IReadOnlyList<BuyerScenarioDto> Scenarios, IReadOnlyList<BuyerPersonaDto> Personas);
