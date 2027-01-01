namespace Sellevate.Ai.Features.Dialog.Buyer;

/// <summary>Only the indicated detail may enter the next model request. Unopened details stay server-side.</summary>
[Flags]
internal enum BuyerDisclosure
{
    None = 0,
    Need = 1,
    History = 2,
    Budget = 4,
    Alternative = 8
}

/// <summary>
/// Snapshot saved with the manager's turn. The approved ceiling and the history never change, the
/// amount the buyer is willing to discuss, the salience of that history and disclosure do.
/// </summary>
internal sealed record BuyerState(
    int Turn,
    int Trust,
    int Interest,
    int Irritation,
    int Patience,
    int? BudgetRubles,
    int Urgency,
    int Readiness,
    int Loyalty,
    int NeedClarity,
    int PastImpact,
    int? OfferRubles,
    ManagerAction Demonstrated,
    BuyerDisclosure Disclosed,
    int Repeats,
    int OverBudgetOffers)
{
    internal static BuyerState Start(BuyerProfile profile)
    {
        var level = (int)profile.Level;
        var persona = profile.Persona;
        var budgetPercent = 97 - persona.PriceSensitivity / 6 - level * 2;
        return new BuyerState(
            Turn: 0,
            Trust: persona.Trust + 12 - level * 6,
            Interest: 28 + (profile.Scenario?.Urgency ?? 40) / 5 - level * 3,
            Irritation: 0,
            Patience: Math.Clamp(persona.Patience + 20 - level * 7, 25, 100),
            BudgetRubles: profile.LimitRubles is { } limit ? Math.Max(1, (int)((long)limit * budgetPercent / 100)) : null,
            Urgency: profile.Scenario?.Urgency ?? 40,
            Readiness: 12 - level * 2,
            Loyalty: profile.Scenario?.Loyalty ?? 45,
            NeedClarity: 0,
            PastImpact: profile.Scenario == null ? 25 : 45 + level * 5,
            OfferRubles: null,
            Demonstrated: ManagerAction.None,
            Disclosed: BuyerDisclosure.None,
            Repeats: 0,
            OverBudgetOffers: 0);
    }
}

internal enum BuyerReaction
{
    Listen,
    Clarify,
    Resist,
    Interrupt,
    Reconsider,
    Share,
    Compare,
    Challenge,
    Arrange,
    Decline,
    Farewell,
    RefusePrice,
    StayInRole
}

internal sealed record BuyerTurn(BuyerState State, ManagerAction Actions, BuyerReaction Reaction, BuyerDisclosure Detail, bool Cheaper)
{
    internal bool EndsCall => Reaction is BuyerReaction.Decline or BuyerReaction.Farewell;
}
