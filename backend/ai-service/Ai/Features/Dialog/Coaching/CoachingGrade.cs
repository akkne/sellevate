using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Sellevate.Ai.Features.Dialog.Models;

namespace Sellevate.Ai.Features.Dialog.Coaching;

/// <summary>A model may grade and select manager turns. It never writes the explanation, quotes or plan into storage.</summary>
internal sealed partial record CoachingGrade(int Score, int Xp, int[] Selected)
{
    internal int Rank(int messageIndex)
    {
        var index = Array.IndexOf(Selected, messageIndex);
        return index >= 0 ? index : int.MaxValue;
    }

    internal static CoachingGrade? Read(string response, List<CoachingEvidence.Turn> turns, DialogXpWeights weights)
    {
        var body = response.Trim();
        if (body.StartsWith("```json", StringComparison.OrdinalIgnoreCase) && body.EndsWith("```", StringComparison.Ordinal))
        {
            body = body[7..^3].Trim();
            if (!body.StartsWith('{'))
            {
                return null;
            }
        }

        if (body.StartsWith('{'))
        {
            try
            {
                using var json = JsonDocument.Parse(body, new JsonDocumentOptions { MaxDepth = 8 });
                return ReadJson(json.RootElement, turns, weights);
            }
            catch (JsonException)
            {
                return ReadLegacy(response, turns);
            }
        }

        return ReadLegacy(response, turns);
    }

    private static CoachingGrade? ReadJson(JsonElement root, List<CoachingEvidence.Turn> turns, DialogXpWeights weights)
    {
        var numbers = new Dictionary<string, int>();
        var selected = new List<int>();
        foreach (var field in root.EnumerateObject())
        {
            if (field.NameEquals("evidence") && field.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var index in field.Value.EnumerateArray())
                {
                    if (index.ValueKind == JsonValueKind.Number && index.TryGetInt32(out var value))
                    {
                        selected.Add(value);
                    }
                }
            }
            else if (field.Value.ValueKind == JsonValueKind.Number && field.Value.TryGetInt32(out var number)
                && !numbers.TryAdd(field.Name, number))
            {
                return null;
            }
        }

        if (!numbers.TryGetValue("score", out var score))
        {
            return null;
        }

        var xp = Math.Clamp(numbers.GetValueOrDefault("confidence"), 0, weights.Confidence) +
            Math.Clamp(numbers.GetValueOrDefault("structure"), 0, weights.Structure) +
            Math.Clamp(numbers.GetValueOrDefault("objection"), 0, weights.Objection) +
            Math.Clamp(numbers.GetValueOrDefault("goal"), 0, weights.Goal);
        var managerTurns = turns.Select(turn => turn.Point.MessageIndex).ToHashSet();
        return new CoachingGrade(score, xp, selected.Where(managerTurns.Contains).Distinct().Take(3).ToArray());
    }

    private static CoachingGrade? ReadLegacy(string response, List<CoachingEvidence.Turn> turns)
    {
        var pair = FinalGrade().Match(response);
        if (!pair.Success || !int.TryParse(pair.Groups[1].Value, out var score) || !int.TryParse(pair.Groups[2].Value, out var xp))
        {
            return null;
        }

        var (learner, _) = LegacyFeedback.SplitTeamSummary(response[..pair.Index]);
        var (_, details) = LegacyFeedback.ExtractSummaryAndContent(learner);
        var text = WebUtility.HtmlDecode(details);
        var selected = turns.Where(turn => text.Contains(turn.Point.Quote, StringComparison.Ordinal))
            .Select(turn => turn.Point.MessageIndex).Take(3).ToArray();
        return new CoachingGrade(score, xp, selected);
    }

    /// <summary>Only the final two dedicated lines count. Quoted examples and inline tags cannot pay XP.</summary>
    [GeneratedRegex(@"(?m)^[ \t]*\[SCORE:(\d+)\][ \t]*\r?\n[ \t]*\[XP:(\d+)\]\s*(?=\z|\[TEAM_SUMMARY\]|\{TEAM_SUMMARY\})", RegexOptions.IgnoreCase)]
    private static partial Regex FinalGrade();
}
