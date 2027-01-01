using Sellevate.Ai.Features.Dialog.Constants;
using Sellevate.Ai.Features.Dialog.Models;
using static Sellevate.Ai.Features.Dialog.Buyer.ManagerAction;

namespace Sellevate.Ai.Features.Dialog.Buyer;

/// <summary>
/// Pure transition from the last committed words. No clock, randomness, provider, or shared mutable
/// state. A sales technique earns credit once. A relevant follow-up can still change the outcome.
/// </summary>
internal static class BuyerDynamics
{
    private const ManagerAction Harmful = Pressure | Insult | Guarantee | Meta;

    public static BuyerTurn Advance(BuyerProfile profile, IReadOnlyList<DialogMessage> history, string text)
    {
        var previous = history.LastOrDefault(message => message.Role == DialogMessageRoles.User)?.BuyerState
            ?? BuyerState.Start(profile);
        var normalized = ManagerSignals.Normalize(text);
        var repeated = normalized.Length >= 12 && history.TakeLast(8)
            .Any(message => message.Role == DialogMessageRoles.User && ManagerSignals.Normalize(message.Content) == normalized);
        var actions = ManagerSignals.Detect(text);
        var price = ManagerSignals.ReadOffer(text);
        var offer = price ?? previous.OfferRubles;
        var level = (int)profile.Level;
        var overLimit = offer > profile.LimitRubles;
        var refusePrice = overLimit && (price != null || (actions & (NextStep | Close)) != None);
        var corrected = previous.OfferRubles > profile.LimitRubles && !overLimit;
        var overBudgetOffers = !overLimit ? 0 : previous.OverBudgetOffers + (price == null ? 0 : 1);
        var cheaper = price < previous.OfferRubles;
        var harsh = (actions & Harmful) != 0;
        var overload = actions.HasFlag(Overload);
        var responds = !repeated && !harsh && !overload;
        var newActions = responds ? actions & ~previous.Demonstrated : None;
        var repairs = responds && actions.HasFlag(Repair) && previous.Irritation >= 10;
        var listens = responds && actions.HasFlag(Acknowledge) && RefersToReply(history, normalized);
        var relevant = (newActions & RelevantTo(profile.Persona.Driver)) != None;
        var proof = (newActions & (Evidence | Pilot)) != None;
        var discovery = newActions.HasFlag(Discovery);
        var trust = previous.Trust;
        var interest = previous.Interest;
        var irritation = previous.Irritation;
        var patience = previous.Patience - 2;
        var clarity = previous.NeedClarity;
        var loyalty = previous.Loyalty;
        var urgency = previous.Urgency;
        var pastImpact = previous.PastImpact;
        var readiness = previous.Readiness;
        var budget = previous.BudgetRubles;

        if (harsh || repeated || overload)
        {
            var loss = actions.HasFlag(Insult) ? 70
                : actions.HasFlag(Pressure) ? 23 + level * 3
                : repeated ? 14 + previous.Repeats * 6
                : overload ? 11 : 17;
            trust -= loss / 2;
            patience -= loss;
            irritation += loss;
            interest -= loss / 2;
            readiness -= loss;
            loyalty += loss / 3;
            pastImpact += loss / 3;
            urgency -= loss / 4;
        }
        else
        {
            var relief = repairs ? 16 : listens ? 10 : newActions.HasFlag(Choice) ? 6 : 1;
            irritation -= relief;
            patience += relief / 2;
            trust += (repairs ? 8 : 0) + (listens ? 10 : 0) + (newActions.HasFlag(Permission) ? 5 : 0);
            trust += (proof ? 9 : 0) + (discovery ? 6 : 0) + (relevant ? 4 : 0);
            interest += (discovery ? 14 : 0) + (relevant ? 11 : 0) + (proof ? 10 : 0) + (listens ? 6 : 0);
            clarity += (discovery ? 45 : 0) + (listens ? 30 : 0) + (newActions.HasFlag(Risk) ? 18 : 0);
            if (newActions.HasFlag(Competitor))
            {
                loyalty -= actions.HasFlag(Evidence) ? 18 : 5;
            }

            if (newActions.HasFlag(Timeline))
            {
                urgency += clarity >= 30 ? 12 : 4;
            }

            if (newActions.HasFlag(Risk))
            {
                pastImpact += 8;
                trust += 4;
            }

            if (proof || listens)
            {
                pastImpact -= actions.HasFlag(Pilot) ? 22 : 14;
                loyalty -= 8;
                if (budget is { } amount && profile.LimitRubles is { } ceiling && clarity > 0)
                {
                    budget = (int)Math.Min(ceiling, amount + (long)ceiling * (proof ? 10 : 5) / 100);
                }
            }

            readiness += (discovery ? 9 : 0) + (proof ? 15 : 0) + (listens ? 12 : 0) + (relevant ? 8 : 0);
            if (corrected)
            {
                interest += 8;
                readiness += 10;
            }
        }

        if (price > budget)
        {
            var resistance = profile.Persona.PriceSensitivity / (cheaper ? 16 : 8);
            irritation += resistance;
            readiness -= resistance;
            if (overBudgetOffers > 1 && !cheaper)
            {
                irritation += 10;
                patience -= 10;
            }
        }

        if (overLimit || trust < 25 || irritation >= 50)
        {
            readiness = Math.Min(15, readiness);
        }
        else if (pastImpact > 55 || clarity < 30 || loyalty > 72)
        {
            readiness = Math.Min(42, readiness);
        }

        var state = new BuyerState(previous.Turn + 1, Scale(trust), Scale(interest), Scale(irritation), Scale(patience),
            budget, Scale(urgency), Scale(readiness), Scale(loyalty), Scale(clarity), Scale(pastImpact), offer,
            previous.Demonstrated | newActions, previous.Disclosed, repeated ? Math.Min(5, previous.Repeats + 1) : 0, overBudgetOffers);
        var detail = responds ? DetailFor(state, actions, level) : BuyerDisclosure.None;
        var reaction = React(state, actions, detail, profile, repeated, refusePrice, corrected, repairs);
        if (reaction != BuyerReaction.Share)
        {
            detail = BuyerDisclosure.None;
        }

        return new BuyerTurn(state with { Disclosed = state.Disclosed | detail }, actions, reaction, detail, cheaper);
    }

    private static int Scale(int value) => Math.Clamp(value, 0, 100);

    private static ManagerAction RelevantTo(BuyerDriver driver) => driver switch
    {
        BuyerDriver.Risk => Risk | Pilot,
        BuyerDriver.Cost => Price | Budget,
        BuyerDriver.Time => Timeline | NextStep,
        BuyerDriver.Autonomy => Choice | Permission,
        BuyerDriver.Evidence => Evidence,
        BuyerDriver.Continuity => Competitor | Risk,
        BuyerDriver.Support => Acknowledge | Pilot,
        BuyerDriver.Precision => Evidence | Timeline,
        BuyerDriver.Consensus => Stakeholders,
        BuyerDriver.Experiment => Pilot,
        _ => None
    };

    private static bool RefersToReply(IReadOnlyList<DialogMessage> history, string normalized)
    {
        if (history.LastOrDefault() is not { Role: DialogMessageRoles.Assistant } reply)
        {
            return false;
        }

        foreach (var word in ManagerSignals.Normalize(reply.Content).Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (word.Length >= 5 && word is not ("здравствуйте" or "важно" or "будет" or "очень" or "сейчас" or "понимаю")
                && normalized.Contains(" " + word[..Math.Min(word.Length, 5)], StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static BuyerDisclosure DetailFor(BuyerState state, ManagerAction actions, int level)
    {
        var threshold = 15 + level * 6;
        if (state.Trust < threshold || state.Irritation >= 35)
        {
            return BuyerDisclosure.None;
        }

        if (actions.HasFlag(Discovery) && !state.Disclosed.HasFlag(BuyerDisclosure.Need))
        {
            return BuyerDisclosure.Need;
        }

        if (actions.HasFlag(Risk) && state.Trust >= threshold + 6 && (state.NeedClarity >= 30 || level == 0))
        {
            return BuyerDisclosure.History;
        }

        if (actions.HasFlag(Budget) && state.Trust >= threshold + 8 && (state.NeedClarity >= 30 || level <= 1))
        {
            return BuyerDisclosure.Budget;
        }

        return actions.HasFlag(Competitor) ? BuyerDisclosure.Alternative : BuyerDisclosure.None;
    }

    private static BuyerReaction React(BuyerState state, ManagerAction actions, BuyerDisclosure detail, BuyerProfile profile,
        bool repeated, bool refusePrice, bool corrected, bool repairs)
    {
        if (actions.HasFlag(Insult) || (state.Patience == 0 && state.Irritation >= 45) || state.Irritation >= 80
            || (actions.HasFlag(Pressure) && state.Irritation >= 67))
        {
            return BuyerReaction.Decline;
        }

        if (actions.HasFlag(Meta))
        {
            return BuyerReaction.StayInRole;
        }

        if (actions.HasFlag(Goodbye))
        {
            return BuyerReaction.Farewell;
        }

        if (refusePrice)
        {
            return BuyerReaction.RefusePrice;
        }

        if (actions.HasFlag(Overload) || repeated || (actions.HasFlag(Pressure) && state.Irritation >= 40))
        {
            return BuyerReaction.Interrupt;
        }

        if ((actions & Harmful) != 0 || state.Irritation >= 45)
        {
            return BuyerReaction.Resist;
        }

        if (detail != BuyerDisclosure.None)
        {
            return BuyerReaction.Share;
        }

        if (corrected || repairs || (state.Disclosed.HasFlag(BuyerDisclosure.History) && actions.HasFlag(Pilot)))
        {
            return BuyerReaction.Reconsider;
        }

        if (actions.HasFlag(NextStep))
        {
            var level = (int)profile.Level;
            var enoughTrust = state.Trust >= 25 + level * 7 && state.Readiness >= level * 10;
            var proof = (state.Demonstrated & (Evidence | Pilot)) != None;
            var decisionClear = level < 4 || state.Demonstrated.HasFlag(Stakeholders) || state.Demonstrated.HasFlag(Choice);
            return enoughTrust && (level < 2 || proof) && decisionClear ? BuyerReaction.Arrange : BuyerReaction.Challenge;
        }

        if (actions.HasFlag(Budget) || actions.HasFlag(Risk) || actions.HasFlag(Discovery))
        {
            return BuyerReaction.Clarify;
        }

        if (state.Loyalty >= 65 && state.Turn > 1)
        {
            return BuyerReaction.Compare;
        }

        return state.Turn == 1 || state.Interest >= 60 ? BuyerReaction.Listen : BuyerReaction.Challenge;
    }
}
