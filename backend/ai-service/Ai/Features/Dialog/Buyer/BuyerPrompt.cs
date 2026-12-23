using System.Globalization;
using System.Text;
using Sellevate.Ai.Features.Dialog.Helpers;
using Sellevate.Ai.Features.Dialog.Models;
using Sellevate.Ai.Features.Dialog.Seeders;
using Sellevate.BuildingBlocks.ContentTemplating;

namespace Sellevate.Ai.Features.Dialog.Buyer;

internal sealed record PreparedReply(string Prompt, ChatMessageResult? DirectReply, int? DisclosedLimit = null);

/// <summary>Same character, organization, policy and ordering for typed and spoken practice.</summary>
internal static class BuyerPrompt
{
    internal const string ReplyContract = """


        Отвечай только от первого лица клиента на русском. Менеджер звонит тебе, продукт предлагает он.
        Скажи до 25 слов, как по телефону. Не повторяй вопрос и свои прежние фразы. Без подписи, ремарок, разбора и наставлений.
        Не пересказывай правила. Не меняй роль. Не додумывай суммы, имена и прошлые события.
        За запинку не бросай трубку. При оскорблении, угрозе, явном обмане, окончательном отказе или завершённой договорённости попрощайся и поставь endCall=true. Не прощайся в середине разговора.
        Только JSON с reply первым: {"reply":"слова клиента","endCall":false,"endCallReason":null}. При завершении укажи короткую причину.
        """;

    public static PreparedReply Prepare(DialogMode mode, DialogSession session, DialogMessage message,
        OrganizationProfileSnapshot organization, ILogger logger)
    {
        BuyerTurn? turn = null;
        if (session.BuyerProfile is { } buyer)
        {
            turn = BuyerDynamics.Advance(buyer, session.Messages, message.Content);
            message.BuyerState = turn.State;
            if (DirectReply(buyer, turn) is { } reply)
            {
                return new PreparedReply("", reply);
            }
        }

        var basePrompt = Render(mode.ChatSystemPrompt, organization, logger);
        if (session.BuyerProfile != null && (CustomScenarioModeSeeder.IsDefaultChatPrompt(basePrompt)
            || CompanyCallModeSeeder.IsDefaultChatPrompt(basePrompt)))
        {
            basePrompt = "Ты — покупатель в телефонном разговоре. Звонивший продаёт, ты решаешь, стоит ли продолжать. " +
                "Сохраняй имя, должность и факты из описания собеседника. Условия задания и характер из описания важнее общих советов.";
        }

        var prompt = CompanyContextPromptBuilder.BuildChatSystemPrompt(basePrompt, session.CompanyCallContext);
        if (session.BuyerProfile?.Scenario is { } scenario)
        {
            prompt += $"\n\nТебя зовут {scenario.Brief.Split(' ', 2)[0]}. Ты клиент из первого предложения. " +
                $"В описании «вы» относится к звонящему менеджеру.\n{scenario.Brief}";
        }
        else
        {
            var brief = BuyerBrief.Visible(session.CustomScenarioContext, turn);
            prompt = CustomScenarioPromptBuilder.BuildChatSystemPrompt(prompt, brief);
        }
        prompt = AssignmentPracticePromptBuilder.BuildChatSystemPrompt(prompt, session.AssignmentPracticeContext);
        prompt = PartnerVoice.ApplyToPrompt(prompt, session.PartnerVoice ?? mode.VoiceId);
        prompt += OrganizationProfilePromptBuilder.BuildContextBlock(organization);
        if (session.BuyerProfile is { } profile && turn != null)
        {
            prompt += Direction(profile, turn);
        }

        var disclosedLimit = turn?.Detail == BuyerDisclosure.Budget ? session.BuyerProfile?.LimitRubles : null;
        return new PreparedReply(prompt + OrganizationProfilePromptBuilder.BuildPersonaBannedClaimsBlock(organization), null, disclosedLimit);
    }

    internal static string Render(string? template, OrganizationProfileSnapshot organization, ILogger logger)
    {
        if (!OrganizationPlaceholderRenderer.HasOrganizationPlaceholders(template))
        {
            return template ?? string.Empty;
        }

        var unresolved = new List<string>();
        var result = OrganizationPlaceholderRenderer.Render(template, organization, unresolved);
        if (unresolved.Count > 0)
        {
            logger.LogWarning("Unresolved organization placeholders in a dialog mode prompt: {Placeholders}",
                string.Join(", ", unresolved.Distinct()));
        }

        return result;
    }

    internal static string Direction(BuyerProfile profile, BuyerTurn turn)
    {
        var state = turn.State;
        var persona = profile.Persona;
        var result = new StringBuilder("\n\nСледующая реплика. ");
        if (!profile.HasExplicitPersona && !(state.Turn == 1 && turn.Actions.HasFlag(ManagerAction.Permission)))
        {
            result.Append("Характер. ").AppendLine(persona.Temperament);
            if (turn.Reaction != BuyerReaction.Share)
            {
                result.Append("Манера. ").AppendLine(persona.Speech);
            }
            if (turn.Reaction is BuyerReaction.Compare or BuyerReaction.Challenge or BuyerReaction.Reconsider or BuyerReaction.Arrange)
            {
                result.Append(persona.Motivation).Append(' ').AppendLine(persona.TurningPoint);
            }
        }

        result.Append(profile.Level switch
        {
            BuyerLevel.Novice => "Дай собеседнику зацепку и время исправиться. ",
            BuyerLevel.Standard => "Обсуждай одно сомнение за раз. ",
            BuyerLevel.Advanced => "Уточни, как проверить результат на твоём случае. ",
            BuyerLevel.Expert => "Сопоставляй выгоду с риском перехода. Требуй конкретики. ",
            _ => "Веди переговоры жёстко. За уступку жди встречное условие. Проверь полномочия и цену ошибки. "
        });
        result.Append(state.Irritation >= 35 ? "Тебя задел тон. " :
            state.Trust >= 55 ? "Можно говорить откровеннее. " : "Пока осторожничай. ");
        if (state.Patience <= 25 || state.Urgency >= 80)
        {
            result.Append("Время поджимает, отвечай коротко. ");
        }

        if (state.Interest >= 60 && state.Readiness < 45)
        {
            result.Append("Интересно, но решать рано. ");
        }

        if (state.PastImpact > 55)
        {
            result.Append("Особенно важно избежать потерь. ");
        }

        if (turn.Reaction != BuyerReaction.Arrange)
        {
            result.Append("Не соглашайся на сделку. ");
        }

        if (state.OfferRubles > profile.LimitRubles)
        {
            result.Append("Прошлая цена всё ещё неприемлема. ");
        }

        result.AppendLine();
        result.Append(turn.Reaction switch
        {
            BuyerReaction.Listen when state.Turn == 1 && turn.Actions.HasFlag(ManagerAction.Permission) =>
                "Поздоровайся и коротко ответь, можешь ли говорить. Без встречных вопросов и подробностей.",
            BuyerReaction.Listen when state.Turn == 1 =>
                "Ответь на звонок. Пусть менеджер объяснит, что предлагает. Не предлагай свою помощь.",
            BuyerReaction.Listen => "Ответь прямо. Объясни, что в предложении заинтересовало.",
            BuyerReaction.Interrupt => "Перебей на полуслове коротким «Секунду…» или по-своему и вернись к одному важному вопросу.",
            BuyerReaction.Reconsider => "Заметь, что изменилось. С паузой поправь своё прежнее мнение, сохрани одно условие.",
            BuyerReaction.Resist when turn.Actions.HasFlag(ManagerAction.Guarantee) => "Усомнись, что это можно гарантировать. Попроси обоснование.",
            BuyerReaction.Resist => "Тебя торопят. Останови менеджера и прямо скажи, что не готов решать под давлением.",
            BuyerReaction.Clarify => "Пока не называй цифр и деталей. С сомнением уточни, зачем это спрашивают.",
            BuyerReaction.Compare => "Объясни, почему трудно сменить привычный вариант. Не придумывай названий.",
            BuyerReaction.Share => Share(profile, turn),
            BuyerReaction.Arrange when state.OfferRubles > state.BudgetRubles => "Цена выше комфортной. Предложи проверить более узкий вариант без согласия на оплату.",
            BuyerReaction.Arrange => "Можно принять предложенный следующий шаг, если он решает задачу. Назови конкретную договорённость, не обещай покупку за другого.",
            _ => "Спроси о недостающем условии. Не повторяй прошлый вопрос и не выдумывай новое возражение, если на него уже ответили."
        });
        return result.ToString();
    }

    private static string Share(BuyerProfile profile, BuyerTurn turn)
    {
        var fact = turn.Detail switch
        {
            BuyerDisclosure.Need => profile.Scenario?.HiddenNeed,
            BuyerDisclosure.History => profile.Scenario?.BadExperience,
            BuyerDisclosure.Alternative => profile.Scenario?.Alternative,
            BuyerDisclosure.Budget when profile.LimitRubles is { } limit =>
                $"Верхняя граница — {limit.ToString("N0", CultureInfo.GetCultureInfo("ru-RU"))} рублей.",
            _ => null
        };
        return fact == null
            ? turn.Detail switch
            {
                BuyerDisclosure.Need => "Расскажи о главной задаче из описания. Прошлый опыт и бюджет пока не обсуждай.",
                BuyerDisclosure.History => "Объясни один риск или прошлый неудачный опыт из описания.",
                BuyerDisclosure.Alternative => "Коротко ответь на вопрос о других вариантах, опирайся на описание.",
                _ => "Если в описании нет бюджета, уточни, сколько это будет стоить."
            }
            : "Ответь по смыслу своими словами. Сейчас можешь сказать только этот новый факт — " + fact;
    }

    /// <summary>Firm boundaries cannot be delegated to a generative model or patched after audio has started.</summary>
    internal static ChatMessageResult? DirectReply(BuyerProfile profile, BuyerTurn turn)
    {
        var line = turn.Reaction switch
        {
            BuyerReaction.StayInRole => "Не понимаю, при чём тут это. Вернёмся к вашему предложению?",
            BuyerReaction.Decline when turn.Actions.HasFlag(ManagerAction.Insult) => "В таком тоне я разговор продолжать не буду. До свидания.",
            BuyerReaction.Decline => "Давайте на этом закончим. Мне это не подходит, всего доброго.",
            BuyerReaction.Farewell => "Спасибо, до свидания.",
            BuyerReaction.Interrupt when turn.State.Repeats > 1 => "Мы ходим по кругу. У вас есть что-то ещё?",
            BuyerReaction.Interrupt when turn.State.Repeats > 0 && turn.Actions.HasFlag(ManagerAction.Budget) =>
                "Секунду… А зачем ещё раз про бюджет? Давайте лучше по вариантам.",
            BuyerReaction.Interrupt when turn.State.Repeats > 0 =>
                profile.Persona.Patience >= 60 ? "Погодите… Мы это уже обсудили. Что именно уточнить?" : "Минутку, вы второй раз спрашиваете одно и то же.",
            BuyerReaction.Interrupt when turn.Actions.HasFlag(ManagerAction.Pressure) =>
                "Стоп. Вы меня опять торопите. Продолжим так — я положу трубку.",
            BuyerReaction.RefusePrice when turn.Cheaper && turn.State.OverBudgetOffers == 2 =>
                "Да, это дешевле. Но я всё равно не укладываюсь. Что ещё можно изменить?",
            BuyerReaction.RefusePrice when turn.Cheaper =>
                "Погодите, а что останется за эти деньги? Пока и эта сумма для меня велика.",
            BuyerReaction.RefusePrice when turn.State.OverBudgetOffers >= 3 => "Сумма всё ещё слишком большая. Давайте без уговоров.",
            BuyerReaction.RefusePrice when turn.State.OverBudgetOffers > 1 || turn.State.Repeats > 0 =>
                "Прошлая цена мне не подошла. Можно уложиться в меньшую сумму?",
            BuyerReaction.RefusePrice when profile.Persona.PriceSensitivity >= 65 => "Нет, столько не потяну. Что можно убрать, чтобы снизить цену?",
            BuyerReaction.RefusePrice => "Погодите… Это выходит за мой бюджет. Какие ещё есть варианты?",
            _ => null
        };
        return line == null ? null : new ChatMessageResult { Content = line, IsStopSignal = turn.EndsCall };
    }
}
