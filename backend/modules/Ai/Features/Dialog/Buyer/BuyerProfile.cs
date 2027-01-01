using Sellevate.Ai.Features.Dialog.Models;

namespace Sellevate.Ai.Features.Dialog.Buyer;

internal enum BuyerLevel
{
    Novice,
    Standard,
    Advanced,
    Expert,
    Professional
}

/// <summary>Frozen at start, including the actual writing, so catalog edits cannot change an active negotiation.</summary>
internal sealed record BuyerProfile(
    BuyerPersona Persona,
    BuyerScenario? Scenario,
    BuyerLevel Level,
    int? LimitRubles,
    bool HasExplicitPersona)
{
    internal static BuyerProfile Create(
        DialogMode mode,
        CompanyCallContext? company,
        CustomScenarioContext? custom,
        AssignmentPracticeContext? assignment,
        BuyerScenario? scenario)
    {
        var requested = ParseLevel(custom?.Difficulty);
        var inherited = assignment?.PersonaDifficulty ?? company?.PersonaDifficulty;
        var level = inherited?.Trim().ToLowerInvariant() switch
        {
            "easy" => BuyerLevel.Novice,
            "hard" => BuyerLevel.Expert,
            "professional" => BuyerLevel.Professional,
            "advanced" => BuyerLevel.Advanced,
            null or "" => requested,
            _ => BuyerLevel.Standard
        };
        var explicitPersona = !string.IsNullOrWhiteSpace(assignment?.PersonaName)
            || !string.IsNullOrWhiteSpace(assignment?.PersonaPersonality)
            || !string.IsNullOrWhiteSpace(company?.PersonaName)
            || !string.IsNullOrWhiteSpace(company?.PersonaPersonality);
        var selected = custom?.PersonaId is { } id ? BuyerCatalog.FindPersona(id) : null;
        var persona = scenario == null
            ? SelectPersona(assignment?.PersonaPersonality ?? company?.PersonaPersonality ?? custom?.Scenario ?? mode.Key)
            : selected != null && !explicitPersona ? selected : BuyerCatalog.GetPersona(scenario);
        var limit = scenario?.BudgetRubles ?? ManagerSignals.ReadLimit(custom?.Scenario ?? company?.CompanyDescription ?? "");
        return new BuyerProfile(persona, scenario, level, limit, explicitPersona);
    }

    internal static BuyerLevel ParseLevel(string? level) => level switch
    {
        null or "standard" => BuyerLevel.Standard,
        "novice" => BuyerLevel.Novice,
        "advanced" => BuyerLevel.Advanced,
        "expert" => BuyerLevel.Expert,
        "professional" => BuyerLevel.Professional,
        _ => throw new InvalidOperationException("Выберите уровень сложности из списка.")
    };

    private static BuyerPersona SelectPersona(string brief)
    {
        var key = 0;
        foreach (var character in brief)
        {
            key = (key * 31 + character) % BuyerPersonas.All.Count;
        }

        return BuyerPersonas.All[key];
    }
}

/// <summary>Stable curated pairing within a motivation. Only public briefs go to the browser.</summary>
internal static class BuyerCatalog
{
    private static readonly IReadOnlyDictionary<string, BuyerScenario> ById =
        BuyerScenarios.All.ToDictionary(scenario => scenario.Id, StringComparer.Ordinal);

    private static readonly IReadOnlyDictionary<string, BuyerPersona> ByPersonaId =
        BuyerPersonas.All.ToDictionary(persona => persona.Id, StringComparer.Ordinal);

    private static readonly IReadOnlyDictionary<string, BuyerPersona> Personalities = MatchPersonas();

    public static IReadOnlyList<BuyerPersonaDto> PublicPersonas { get; } = BuildPublicPersonas();

    public static IReadOnlyList<BuyerScenarioDto> PublicCases { get; } =
        BuyerScenarios.All.Select(scenario => new BuyerScenarioDto(
            scenario.Id, scenario.Industry, scenario.Title, scenario.Brief, scenario.Goal)).ToArray();

    public static BuyerScenario Find(string id)
        => ById.TryGetValue(id, out var scenario)
            ? scenario
            : throw new InvalidOperationException("Такого сценария нет в библиотеке. Выберите другой.");

    public static BuyerPersona GetPersona(BuyerScenario scenario) => Personalities[scenario.Id];

    public static BuyerPersona FindPersona(string id)
        => ByPersonaId.TryGetValue(id, out var persona)
            ? persona
            : throw new InvalidOperationException("Такого психотипа нет в библиотеке. Выберите другой.");

    private static IReadOnlyList<BuyerPersonaDto> BuildPublicPersonas()
    {
        var cases = BuyerScenarios.All.ToLookup(scenario => GetPersona(scenario).Id, scenario => scenario.Id);
        return BuyerPersonaCards.All.Select(card =>
        {
            var persona = FindPersona(card.Id);
            return new BuyerPersonaDto(persona.Id, persona.Title, Focus(persona.Driver), card.Description,
                [card.Example, card.FollowUp], cases[card.Id].ToArray());
        }).ToArray();
    }

    private static string Focus(BuyerDriver driver) => driver switch
    {
        BuyerDriver.Risk => "Риски",
        BuyerDriver.Cost => "Деньги",
        BuyerDriver.Time => "Время",
        BuyerDriver.Autonomy => "Самостоятельность",
        BuyerDriver.Evidence => "Доказательства",
        BuyerDriver.Continuity => "Привычный порядок",
        BuyerDriver.Support => "Поддержка",
        BuyerDriver.Precision => "Точность условий",
        BuyerDriver.Consensus => "Мнение команды",
        BuyerDriver.Experiment => "Проба на практике",
        _ => throw new ArgumentOutOfRangeException(nameof(driver))
    };

    /// <summary>Start near the current case, then rotate through suitable alternatives as the skill recurs.</summary>
    internal static BuyerScenario? Recommend(BuyerDriver challenge, BuyerProfile current, int recentAttempts)
    {
        var library = BuyerScenarios.All;
        var start = library.TakeWhile(item => current.Scenario is { } scenario
            ? item.Id != scenario.Id
            : GetPersona(item).Id != current.Persona.Id).Count();
        return library.Skip(start).Concat(library.Take(start))
            .Where(item => item.Driver == challenge && item.Industry != current.Scenario?.Industry
                && GetPersona(item).Id != current.Persona.Id)
            .Skip(recentAttempts)
            .FirstOrDefault();
    }

    private static Dictionary<string, BuyerPersona> MatchPersonas()
    {
        var matches = new Dictionary<string, BuyerPersona>(StringComparer.Ordinal);
        foreach (var group in BuyerScenarios.All.GroupBy(scenario => scenario.Driver))
        {
            var personas = BuyerPersonas.All.Where(persona => persona.Driver == group.Key).ToArray();
            var index = 0;
            foreach (var scenario in group)
            {
                matches.Add(scenario.Id, personas[index++ % personas.Length]);
            }
        }

        return matches;
    }
}
