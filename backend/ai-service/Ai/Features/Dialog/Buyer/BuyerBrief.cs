using System.Text.RegularExpressions;
using Sellevate.Ai.Features.Dialog.Models;

namespace Sellevate.Ai.Features.Dialog.Buyer;

/// <summary>
/// Optional progressive disclosure for free briefs. Only separate, explicitly labelled sentences
/// are delayed. Always retain the opening role and leave ambiguous prose and assignments intact.
/// Catalog facts live in separate fields and never rely on this heuristic.
/// </summary>
internal static partial class BuyerBrief
{
    internal static CustomScenarioContext? Visible(CustomScenarioContext? context, BuyerTurn? turn)
    {
        if (context == null || turn == null || string.IsNullOrWhiteSpace(context.Scenario))
        {
            return context;
        }

        var lines = Sentences().Split(context.Scenario.Trim());
        if (lines.Length == 1)
        {
            return context;
        }

        var visible = new List<string> { lines[0] };
        foreach (var line in lines.Skip(1))
        {
            var detail = Kind(line);
            if (detail == BuyerDisclosure.None || turn.State.Disclosed.HasFlag(detail))
            {
                visible.Add(line);
            }
        }

        if (visible.Count == lines.Length)
        {
            return context;
        }

        return new CustomScenarioContext { Scenario = string.Join(' ', visible) };
    }

    private static BuyerDisclosure Kind(string line)
    {
        if (Limit().IsMatch(line) && ManagerSignals.ReadLimit(line) != null)
        {
            return BuyerDisclosure.Budget;
        }

        if (History().IsMatch(line))
        {
            return BuyerDisclosure.History;
        }

        if (Alternative().IsMatch(line))
        {
            return BuyerDisclosure.Alternative;
        }

        return Need().IsMatch(line) ? BuyerDisclosure.Need : BuyerDisclosure.None;
    }

    [GeneratedRegex(@"(?<=[.!?])\s+|[\r\n]+")]
    private static partial Regex Sentences();

    [GeneratedRegex(@"^(?:наш |мой |его |её |ее )?(?:бюджет|лимит|потолок)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Limit();

    [GeneratedRegex(@"^(?:раньше|однажды|в прошлый раз|прошлый опыт|негативный опыт|при прошлом|в прошлом году)\b", RegexOptions.IgnoreCase)]
    private static partial Regex History();

    [GeneratedRegex(@"^(?:(?:уже |сейчас )?работа(?:ю|ем|ешь|ет) с |поставщик уже |есть поставщик|конкурент|альтернатива)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Alternative();

    [GeneratedRegex(@"^(?:нельзя|критично|главное|особенно важно|(?:нам |мне )?нужн(?:а|о|ы)|скрытая потребность)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Need();
}
