using System.Globalization;
using System.Text.RegularExpressions;
using Sellevate.Ai.Features.Dialog.Models;

namespace Sellevate.Ai.Features.Dialog.Buyer;

/// <summary>Validate the spoken words, even inside a correctly shaped provider response.</summary>
internal static partial class BuyerReplyGuard
{
    /// <summary>Do not publish a dangling comma before a partial provider field. Russian words can stream immediately.</summary>
    internal static bool CanFollowClause(string remainder)
    {
        var next = remainder.AsSpan().TrimStart();
        return !next.IsEmpty && char.IsLetterOrDigit(next[0])
            && (!char.IsAsciiLetter(next[0]) || (next.IndexOfAny(' ', '.', ',') >= 0 && !ControlField().IsMatch(next)));
    }

    internal static string BeforeControlField(string text)
    {
        var marker = ControlField().Match(text);
        return marker.Success ? text[..marker.Index].TrimEnd(' ', '\t', '\n', '\r', '"', '\'', '{', '[', '(', ',', ';', ':', '—', '–') : text;
    }

    [GeneratedRegex(@"\b(?:endCall(?:Reason)?|buyerState|needClarity|pastImpact|system_prompt)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ControlField();

    internal static (string Content, bool Ended) Validate(IReadOnlyList<DialogMessage> history,
        string content, bool ended, int? disclosedLimit, bool checkEcho)
    {
        var spoken = BeforeControlField(content);
        if (disclosedLimit is { } limit && !ManagerSignals.StatesLimit(spoken, limit))
        {
            var amount = limit.ToString("N0", CultureInfo.GetCultureInfo("ru-RU")).Replace('\u00a0', ' ');
            var currency = limit % 100 is >= 11 and <= 14 ? "рублей" : (limit % 10) switch
            {
                1 => "рубль",
                2 or 3 or 4 => "рубля",
                _ => "рублей"
            };
            return ($"Мой предел — {amount} {currency}. Что можно предложить в этих рамках?", false);
        }

        if (spoken.Length == 0)
        {
            return (ended ? "Спасибо, до свидания." : "Простите, можете уточнить?", ended);
        }

        return checkEcho && RepairEcho(history, spoken) is { } repair ? (repair, false) : (spoken, ended);
    }

    internal static bool MayEcho(IReadOnlyList<DialogMessage> history, string firstSentence)
    {
        if (history.Count == 0 || history[^1].BuyerState == null)
        {
            return false;
        }

        return StartsWith(history[^1].Content, firstSentence) ||
            (history.Count > 1 && StartsWith(history[^2].Content, firstSentence));
    }

    private static bool StartsWith(string line, string firstSentence)
        => line.Length >= 12 && line.AsSpan().TrimStart().StartsWith(firstSentence, StringComparison.OrdinalIgnoreCase);

    internal static string? RepairEcho(IReadOnlyList<DialogMessage> history, string reply)
    {
        if (history.Count == 0 || history[^1].BuyerState is not { } state || reply.Length < 12)
        {
            return null;
        }

        if (history.Count > 1 && history[^2].Content.AsSpan().Trim().Equals(reply.AsSpan().Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return state.Irritation >= 25 ? "Давайте всё же вернёмся к моему вопросу."
                : "Погодите… Может, я неясно объясняю? Как вы поняли мою задачу?";
        }

        var manager = history[^1].Content;
        if (!manager.AsSpan().Trim().Equals(reply.AsSpan().Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var action = ManagerSignals.Detect(manager);
        if (action.HasFlag(ManagerAction.Pressure))
        {
            return "Нет, сейчас я такое решение принимать не буду.";
        }

        if (action.HasFlag(ManagerAction.Permission) || state.Turn == 1)
        {
            return "Да, слушаю. По какому поводу звоните?";
        }

        return action.HasFlag(ManagerAction.Risk)
            ? "Сначала поясните, как вы подстрахуетесь, если что-то пойдёт не так."
            : "Не совсем понимаю, о чём вы. Можете привести пример?";
    }
}
