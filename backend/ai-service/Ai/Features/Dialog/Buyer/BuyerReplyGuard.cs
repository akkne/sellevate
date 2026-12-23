using Sellevate.Ai.Features.Dialog.Models;

namespace Sellevate.Ai.Features.Dialog.Buyer;

/// <summary>Repair a word-for-word loop before playback. Short social echoes are allowed.</summary>
internal static class BuyerReplyGuard
{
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
