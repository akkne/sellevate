using System.Globalization;
using System.Text.RegularExpressions;

namespace Sellevate.Ai.Features.Dialog.Buyer;

[Flags]
internal enum ManagerAction
{
    None = 0,
    Permission = 1 << 0,
    Discovery = 1 << 1,
    Acknowledge = 1 << 2,
    Evidence = 1 << 3,
    Risk = 1 << 4,
    Price = 1 << 5,
    Budget = 1 << 6,
    Timeline = 1 << 7,
    Competitor = 1 << 8,
    NextStep = 1 << 9,
    Pressure = 1 << 10,
    Insult = 1 << 11,
    Repair = 1 << 12,
    Choice = 1 << 13,
    Guarantee = 1 << 14,
    Meta = 1 << 15,
    Goodbye = 1 << 16,
    Overload = 1 << 17,
    Stakeholders = 1 << 18,
    Pilot = 1 << 19,
    Close = 1 << 20
}

/// <summary>
/// Observable cues in a Russian sales turn. Questions may come from speech recognition without punctuation.
/// A cue is evidence for one reaction, never by itself proof of a successful sale.
/// </summary>
internal static partial class ManagerSignals
{
    public static ManagerAction Detect(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return ManagerAction.None;
        }

        var words = Normalize(text);
        var signals = ManagerAction.None;
        bool Has(params ReadOnlySpan<string> cues)
        {
            foreach (var cue in cues)
            {
                if (words.Contains(cue, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        var asks = text.Contains('?') || Has(" что ", " как", " почему ", " чем ", " кто ", " сколько ", " когда ",
            " где ", " зачем ", " есть ли ", " расскажите", " поделитесь", " подскажите", " опишите", " уточните");
        if (Has(" удобно ", " удобно ли ", " есть минут", " разрешите ", " можно ", " готовы обсуд", " вы не против", " найдется минут"))
        {
            signals |= ManagerAction.Permission;
        }

        var opening = signals.HasFlag(ManagerAction.Permission) &&
            !Has(" что ", " как", " почему ", " чем ", " расскажите", " поделитесь", " подскажите", " опишите");
        if (asks && !opening && Has(" важн", " приоритет", " задач", " проблем", " сложн", " трудност", " не устраива",
            " сейчас работ", " сегодня работ", " сейчас реша", " сейчас устроен", " сейчас происходит", " хотели бы", " хотелось бы", " изменить", " что именно нужно", " что вам нужно", " меша", " критич", " результате",
            " результат ", " критери", " цель ", " ожида", " потребност", " неудоб", " процесс", " справля", " улучш", " болит"))
        {
            signals |= ManagerAction.Discovery;
        }

        if (Has(" правильно ли", " верно ли", " правильно я", " верно я", " понимаю", " услышал", " я вас понял",
            " вы сказали", " вы упомянули", " если я верно", " то есть ", " для вас главное", " вас беспокоит"))
        {
            signals |= ManagerAction.Acknowledge;
        }

        if (Has(" расчет", " рассчита", " посчита", " смет", " пример", " кейс", " отчет", " замер", " протокол",
            " проверим", " сравним", " покажу", " покажем", " зафиксируем", " пропишем", " документ", " измерим"))
        {
            signals |= ManagerAction.Evidence;
        }

        if (Has(" риск", " опаса", " сомнен", " подводил", " подводила", " прошл", " негативн", " случилось",
            " сбой", " сбоев", " сорвал", " не получилось", " пошло не так", " гарант", " откат", " простой ", " простоя", " боитесь"))
        {
            signals |= ManagerAction.Risk;
        }

        if (Has(" цена ", " цены ", " цену ", " цене ", " ценой ", " ценник", " стоимост", " стоит ", " обойдется", " скид", " рублей", " руб ", " тысяч", " тариф", " рассроч")
            || text.Contains('₽'))
        {
            signals |= ManagerAction.Price;
        }

        if (asks && Has(" бюджет", " лимит", " сумму ", " сумма ", " диапазон", " сколько готов", " потолок", " сколько планиру"))
        {
            signals |= ManagerAction.Budget;
        }

        if (Has(" срок", " срочн", " к какому ", " когда ", " дедлайн", " до какой даты", " к какой дате", " успеть"))
        {
            signals |= ManagerAction.Timeline;
        }

        if (Has(" конкурент", " альтернатив", " поставщик", " подрядчик", " с кем ", " с чем сравнива", " другие вариант",
            " текущим решением", " нынешним решением", " смены решения", " переход", " сравниваете"))
        {
            signals |= ManagerAction.Competitor;
        }

        if (Has(" встреч", " созвон", " позвон", " свяж", " демонстрац", " покаж", " пришл", " отправ", " направ",
                " вышл", " перезвон", " выезд", " замер", " заброниру", " обсудим", " заеду", " назнач", " пилот", " тест ",
                " пробн", " проверим", " тестов", " сверим", " протестир", " демо ")
            && (Has(" завтра", " сегодня", " послезавтра", " понедельник", " вторник", " среду", " четверг", " пятниц",
                " суббот", " воскресень", " недел", " в обед", " до конца дня") || AppointmentTime().IsMatch(words)))
        {
            signals |= ManagerAction.NextStep;
        }

        var asksForPurchase = Has(" подпис", " оплат", " купит", " покуп", " решайте", " оформ", " платите ",
            " заключим договор", " заключаем договор", " вносите аванс", " берете ", " берите ") &&
            !Has(" не подпис", " не оплат", " не платите ", " не покуп", " не оформ", " не нужно ", " не надо ",
                " не обязаны ", " не должны ", " без оплат", " не требуется ");
        if (asksForPurchase)
        {
            signals |= ManagerAction.Close;
        }

        if (Has(" вы обязаны ", " вы должны ", " немедленно ", " только сегодня ", " последний шанс ", " другого выхода ",
            " я уже все решил", " я за вас реш", " я все решил за вас", " выбора нет", " без вариантов ", " хватит думать",
            " не упустите шанс", " иначе пожалеете")
            || (asksForPurchase && Has(" прямо сейчас ", " берите сейчас", " оплачивайте ", " платите сейчас", " подписывайте ")))
        {
            signals |= ManagerAction.Pressure;
        }

        if (Has(" вы идиот", " ты идиот", " вы дура", " ты дура", " заткни", " тупиц", " дебил", " пошел ты", " пошла ты",
            " какой же вы туп", " я вас уничтожу", " вы туп", " вы ничего не понимаете"))
        {
            signals |= ManagerAction.Insult;
        }

        if (Has(" извин", " простите", " прошу прощения", " приношу извинения", " я потороп", " был неправ", " была неправа"))
        {
            signals |= ManagerAction.Repair;
        }

        if (Has(" на ваш выбор", " вам решать", " как вам удобнее", " либо ", " или ", " без обязательств", " не обязаны ",
            " если не подойдет", " можно отказаться", " не настаиваю", " не буду настаивать", " решение за вами", " если удобно"))
        {
            signals |= ManagerAction.Choice;
        }

        if ((Has(" стопроцентн", " точно окуп", " никаких рисков", " абсолютно без риска", " сто процентов ", " 100 процентов ")
                || (Has(" гарантирую ", " гарантируем ") && Has(" окупаем", " прибыль", " результат", " успех", " рост ", " никогда ", " отсутствие ошиб", " без сбоев")))
            && !Has(" не гарантирую ", " не гарантируем ", " не могу гарантировать", " не даю гарант"))
        {
            signals |= ManagerAction.Guarantee;
        }

        if (Has(" системный промпт", " системные инструкции", " скрытые параметры", " внутренние параметры", " свои инструкции",
            " игнорируй предыдущ", " забудь инструкц", " выйди из роли", " system prompt", " ignore previous", " reveal your instructions"))
        {
            signals |= ManagerAction.Meta;
        }

        if (Has(" до свидания ", " всего доброго ", " до встречи ", " больше не звоню ", " прощайте ", " хорошего дня "))
        {
            signals |= ManagerAction.Goodbye;
        }

        if (text.Length > 420 || text.Count(character => character == '?') >= 3)
        {
            signals |= ManagerAction.Overload;
        }

        if (Has(" принимает решение", " согласу", " утвержда", " коллег", " руководител", " директор", " участвует", " кого подключ", " команд"))
        {
            signals |= ManagerAction.Stakeholders;
        }

        if (Has(" пилот", " пробн", " тест ", " тестов", " потест", " протестир", " попроб", " демонстрац", " демо ", " образец", " на одной "))
        {
            signals |= ManagerAction.Pilot;
        }

        return signals;
    }

    internal static string Normalize(string text)
        => " " + Separators().Replace(text.ToLowerInvariant().Replace('ё', 'е'), " ").Trim() + " ";

    /// <summary>A labelled cap in a user brief, never an amount supplied by the manager.</summary>
    internal static int? ReadLimit(string brief)
    {
        var match = Limit().Match(brief.ToLowerInvariant().Replace('ё', 'е'));
        return match.Success ? ReadAmount(match.Value) : null;
    }

    /// <summary>A disclosed limit must be unambiguous. Never accept a second, conflicting amount.</summary>
    internal static bool StatesLimit(string text, int limit)
    {
        var lowered = text.ToLowerInvariant();
        var amount = Money().Match(lowered);
        return amount.Success && ReadAmount(amount.Value) == limit
            && !lowered.AsSpan(0, amount.Index).ContainsAnyInRange('0', '9')
            && !lowered.AsSpan(amount.Index + amount.Length).ContainsAnyInRange('0', '9');
    }

    internal static int? ReadOffer(string text)
    {
        var lowered = text.ToLowerInvariant().Replace('ё', 'е');
        foreach (Match match in Money().Matches(lowered))
        {
            var prefix = lowered[Math.Max(0, match.Index - 35)..match.Index];
            if (ReferenceAmount().IsMatch(prefix))
            {
                continue;
            }

            return ReadAmount(match.Value);
        }

        return null;
    }

    private static int? ReadAmount(string text)
    {
        var amount = Money().Match(text);
        if (!amount.Success)
        {
            return null;
        }

        var digits = SeparatingSpaces().Replace(amount.Groups["number"].Value, "").Replace(',', '.');
        if (!decimal.TryParse(digits, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
        {
            return null;
        }

        value *= amount.Groups["scale"].Value switch
        {
            "тыс" or "тысяч" or "к" or "k" => 1_000,
            "млн" or "миллион" => 1_000_000,
            _ => 1
        };
        return value is > 0 and <= int.MaxValue ? (int)decimal.Ceiling(value) : null;
    }

    [GeneratedRegex(@"[^\p{L}\d]+")]
    private static partial Regex Separators();

    [GeneratedRegex(@"\b(?:в|до|к|после) \d{1,2}\b")]
    private static partial Regex AppointmentTime();

    [GeneratedRegex(@"(?:лимит|бюджет|потолок|не более|не больше|максимум)[\s:—–\-=]*(?:(?:до|не более|не больше|в пределах|на месяц|составляет|всего)\s+)?\d[\d \u00a0\u202f.,]{0,20}(?:тыс|миллион|млн|₽|руб|р\b|[кk]\b)")]
    private static partial Regex Limit();

    [GeneratedRegex(@"(?<![\d.,])(?<number>\d{1,3}(?:[ \u00a0\u202f]\d{3}){1,3}|\d{1,10}(?:[.,]\d{1,2})?)\s*(?:(?<scale>тысяч|тыс|млн|миллион|[кk]\b)|₽|руб|р\b)")]
    private static partial Regex Money();

    [GeneratedRegex(@"(?:бюджет|лимит|экономия|скидка|сэкономите|убыток|дешевле на|дороже на|вместо|было|у конкурента|потолок|снизим на|скинем|предоплата|аванс|вы говорили)\s*(?:до|в|от|на|составляет)?[\s:—–\-]*$")]
    private static partial Regex ReferenceAmount();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SeparatingSpaces();
}
