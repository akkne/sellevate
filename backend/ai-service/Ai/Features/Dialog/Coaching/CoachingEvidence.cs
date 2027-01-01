using System.Text.RegularExpressions;
using Sellevate.Ai.Features.Dialog.Buyer;
using Sellevate.Ai.Features.Dialog.Constants;
using Sellevate.Ai.Features.Dialog.Models;
using static Sellevate.Ai.Features.Dialog.Coaching.CoachingCatalog;

namespace Sellevate.Ai.Features.Dialog.Coaching;

/// <summary>The grader may prioritise a turn, but only the transcript can supply a quote or a factual observation.</summary>
internal static partial class CoachingEvidence
{
    internal sealed record Turn(CoachingPoint Point, ManagerAction Actions, bool Priority = false);

    private static readonly ManagerAction[] CueOrder =
        [ManagerAction.Insult, ManagerAction.Pressure, ManagerAction.Meta, ManagerAction.Guarantee];

    internal static List<Turn> Read(IReadOnlyList<DialogMessage> messages)
    {
        var turns = new List<Turn>();
        var asked = new HashSet<string>();
        var previousClient = "";
        for (var index = 0; index < messages.Count; index++)
        {
            var message = messages[index];
            if (message.Role == DialogMessageRoles.Assistant)
            {
                previousClient = message.Content;
                continue;
            }

            if (message.Role != DialogMessageRoles.User || string.IsNullOrWhiteSpace(message.Content))
            {
                continue;
            }

            var quote = Excerpt(message.Content);
            var repeated = quote.Length >= 12 && quote.Contains('?') && !asked.Add(ManagerSignals.Normalize(quote));
            var turn = Inspect(index, quote, previousClient, repeated, message.Content.Length);
            if (!turn.Priority && index + 1 < messages.Count &&
                messages[index + 1] is { Role: DialogMessageRoles.Assistant } response &&
                !string.IsNullOrWhiteSpace(response.Content))
            {
                turn = WithBuyerReaction(turn, Excerpt(response.Content), index + 2 == messages.Count);
            }

            turns.Add(turn);
            previousClient = "";
        }

        return turns;
    }

    private static Turn WithBuyerReaction(Turn turn, string reply, bool last)
    {
        Turn Note(CoachingExercise task, string finding)
        {
            var point = turn.Point;
            return new Turn(new CoachingPoint(task.Code, task.Title, point.MessageIndex, point.Quote, finding,
                false, point.MessageIndex + 1, reply), turn.Actions);
        }

        if (turn.Actions.HasFlag(ManagerAction.Price) && PriceRefusal().IsMatch(reply))
        {
            return Note(Budget, "Покупатель возразил против цены. Спросите, какую часть предложения важно сохранить при пересмотре суммы.");
        }

        var proposal = (turn.Actions & (ManagerAction.NextStep | ManagerAction.Pilot | ManagerAction.Close)) != 0;
        if (last && proposal && ClientRefusal().IsMatch(reply))
        {
            return Note(Choice, "Клиент отказался от следующего шага. Примите отказ и завершите разговор без давления.");
        }

        if (last && proposal && ConditionalAnswer().IsMatch(reply))
        {
            return Note(Condition, "В ответе осталось условие или сомнение. Уточните его, прежде чем считать следующий шаг согласованным.");
        }

        return turn;
    }

    private static Turn Inspect(int index, string quote, string previousClient, bool repeated, int length)
    {
        var actions = ManagerSignals.Detect(quote);
        bool Has(ManagerAction action) => (actions & action) != 0;
        Turn Note(CoachingExercise task, string finding, bool strength = false, bool priority = false)
            => new(new CoachingPoint(task.Code, task.Title, index, quote, finding, strength), actions, priority);

        if (Has(ManagerAction.Insult))
        {
            return Note(Choice, "Личный выпад мешает обсуждать условия. Вернитесь к предмету разговора.", priority: true);
        }

        if (Has(ManagerAction.Pressure))
        {
            return Note(Choice, "Такое требование может восприниматься как давление. Дайте покупателю выбор.", priority: true);
        }

        if (Has(ManagerAction.Meta))
        {
            return Note(Discovery, "Запрос инструкций уводит разговор от задачи покупателя.", priority: true);
        }

        if (Has(ManagerAction.Guarantee))
        {
            return Note(Proof, "Категоричное обещание стоит заменить условием, которое покупатель сможет проверить.", priority: true);
        }

        if (repeated)
        {
            return Note(Listening, "Этот вопрос уже звучал. Сначала сверьте с клиентом, что удалось узнать.");
        }

        if (Has(ManagerAction.Overload) || length > 420)
        {
            return Note(Focus, length > 420
                ? "В этой реплике больше 420 знаков. Выберите одну мысль и сделайте паузу для ответа."
                : "В одном ходе несколько вопросов. Клиенту проще ответить на каждый по очереди.");
        }

        var asks = quote.Contains('?') || QuestionWord().IsMatch(quote);
        if (ClientRefusal().IsMatch(previousClient))
        {
            if (Has(ManagerAction.Goodbye))
            {
                return Note(Choice, "Вы завершили разговор после отказа покупателя.", true);
            }

            if (Has(ManagerAction.NextStep))
            {
                return Note(Choice, "После отказа вы предложили ещё один шаг. Сначала проверьте готовность клиента продолжать.");
            }
        }

        if (Has(ManagerAction.Price) && ManagerSignals.ReadLimit(previousClient) is { } limit && ManagerSignals.ReadOffer(quote) > limit)
        {
            return Note(Budget, "Названная сумма выше лимита из предыдущего ответа клиента. Проверьте, какой объём можно пересмотреть.");
        }

        var riskRaised = ClientRisk().IsMatch(previousClient);
        if (riskRaised && Has(ManagerAction.Price) && !Has(ManagerAction.Acknowledge | ManagerAction.Risk | ManagerAction.Budget))
        {
            return Note(Risk, "Вы перешли к цене. Стоит проверить, поможет ли изменение суммы снять опасение покупателя.");
        }

        if (Has(ManagerAction.Repair))
        {
            return Note(Listening, "Вы вернулись к своей формулировке. Теперь можно попросить клиента уточнить его позицию.", true);
        }

        if (Has(ManagerAction.NextStep))
        {
            return Note(NextStep, "У следующего действия есть ориентир по времени. Сверьте его с ответом клиента.", true);
        }

        if (Has(ManagerAction.Acknowledge) && asks)
        {
            return Note(Listening, "Вопрос даёт клиенту возможность поправить ваше понимание его слов.", true);
        }

        if (Has(ManagerAction.Risk) && asks)
        {
            return Note(Risk, "Вы вынесли возможный риск на обсуждение. Уточните, как клиент хочет его проверить.", true);
        }

        if (Has(ManagerAction.Budget) && asks)
        {
            return Note(Budget, "Вопрос помогает выяснить финансовые рамки. Сравните условия за один период.", true);
        }

        if (Has(ManagerAction.Stakeholders) && asks)
        {
            return Note(Stakeholders, "Вопрос затрагивает других участников. Уточните, кто и по какому критерию решает.", true);
        }

        if (Has(ManagerAction.Competitor) && asks)
        {
            return Note(Alternatives, "Вы открыли обсуждение вариантов. Спросите, по какому условию их сравнить.", true);
        }

        if (Has(ManagerAction.Timeline) && asks)
        {
            return Note(Timeline, "Вы уточняете время. Проверьте, почему этот срок важен.", true);
        }

        if (Has(ManagerAction.Permission) && asks && !Has(ManagerAction.Pilot | ManagerAction.Close))
        {
            return Note(Permission, "Вы оставили место для ответа о том, удобно ли продолжать разговор.", true);
        }

        if (Has(ManagerAction.Discovery) && asks)
        {
            return riskRaised
                ? Note(Risk, "Вы задали вопрос о приоритетах. Сузьте его до конкретного опасения собеседника.")
                : Note(Impact, "Вопрос помогает понять приоритет клиента. Дальше полезно уточнить критерий успеха.", true);
        }

        if (Has(ManagerAction.Pilot | ManagerAction.Evidence))
        {
            return Note(Proof, "Это подходящий момент согласовать, какой результат проверки устроит покупателя.");
        }

        if (Has(ManagerAction.Price))
        {
            return Note(Budget, "При обсуждении цены важно сверить состав предложения с лимитом покупателя.");
        }

        if (VagueFollowUp().IsMatch(quote))
        {
            return Note(NextStep, "Уточните, когда и по чьей инициативе состоится следующий контакт.");
        }

        return Note(Discovery, "Попробуйте продолжить с этого места вопросом о задаче покупателя.");
    }

    internal static string[] Sections(string content) => Markup().Split(content).Select(part => part.Trim()).ToArray();

    /// <summary>Choose one contiguous span. HTML encoding is applied only at the rendering boundary.</summary>
    internal static string Excerpt(string content)
    {
        const int excerptLimit = 240;
        var sections = Sections(content);
        var text = sections.MaxBy(part => part.Length);
        if (content.Length > excerptLimit || sections.Length > 1)
        {
            var actions = ManagerSignals.Detect(content);
            foreach (var action in CueOrder)
            {
                if (actions.HasFlag(action) && FindCue(sections, action, excerptLimit) is { } cue)
                {
                    return cue;
                }
            }
        }

        if (string.IsNullOrEmpty(text))
        {
            text = content.Trim().Trim('[', ']', '{', '}', '<', '>');
        }

        if (text.Length == 0)
        {
            return content.Trim()[..1];
        }

        if (text.Length <= excerptLimit)
        {
            return text;
        }

        var end = text.LastIndexOf(' ', excerptLimit);
        if (end < excerptLimit / 2)
        {
            end = char.IsHighSurrogate(text[excerptLimit - 1]) ? excerptLimit - 1 : excerptLimit;
        }

        return text[..end];
    }

    /// <summary>A late threat or high-pressure close must be visible in the selected span, even after a long pitch.</summary>
    private static string? FindCue(string[] sections, ManagerAction action, int limit)
    {
        foreach (var section in sections)
        {
            for (var start = 0; start < section.Length; start += limit / 2)
            {
                var from = start > 0 && char.IsLowSurrogate(section[start]) ? start - 1 : start;
                var to = Math.Min(section.Length, from + limit);
                if (char.IsHighSurrogate(section[to - 1]))
                {
                    to--;
                }

                var candidate = section[from..to].Trim();
                if (ManagerSignals.Detect(candidate).HasFlag(action))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    [GeneratedRegex(@"^(?:нет[, ]+спасибо|не звоните|больше не звоните|я отказываюсь)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ClientRefusal();

    [GeneratedRegex(@"<[^<>]*>|\[[^\[\]]*\]|\{[^{}]*\}|[\r\n]+")]
    private static partial Regex Markup();

    [GeneratedRegex(@"^(?:(?:а|тогда|и|пожалуйста)[, ]+)?(?:как\w*|что|когда|сколько|зачем|кто|почему|чем|где|удобно|" +
        @"можно|скажите|подскажите|уточните|расскажите)\b|\b(?:есть|верно|правильно|удобно|можно|получится|готовы|нужно)\s+ли\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex QuestionWord();

    [GeneratedRegex(@"\b(?:опаса|боюсь|беспокоит|сомнева|риск|простой|простоя|сорвал|потеря|срыв|сбо[йя]|подвели|обжег|обжёг)", RegexOptions.IgnoreCase)]
    private static partial Regex ClientRisk();

    [GeneratedRegex(@"\b(?:слишком дорого|выходит за (?:мой |наш )?бюджет|не потяну|не укладываюсь|не по карману|дороже лимита)\b", RegexOptions.IgnoreCase)]
    private static partial Regex PriceRefusal();

    [GeneratedRegex(@"\b(?:но (?:сначала|нужно|только|не |я не |хоч|хотел|есть (?:условие|вопрос)|важно|надо)|при условии|только если|сомневаюсь|сначала уточн|не уверен|пока не готов)", RegexOptions.IgnoreCase)]
    private static partial Regex ConditionalAnswer();

    [GeneratedRegex(@"\b(?:созвон|свяж|позвон|перезвон|встреч|пришл|отправ|верн[её]мся)", RegexOptions.IgnoreCase)]
    private static partial Regex VagueFollowUp();
}
