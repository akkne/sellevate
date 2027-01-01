using NUnit.Framework;
using Sellevate.Ai.Features.Dialog.Buyer;

namespace Sellevate.Ai.Tests.Research;

/// <summary>Verify the decisions and private state for each of the 60 recorded negotiation turns.</summary>
[TestFixture]
[NonParallelizable]
public sealed class BuyerLevelStudy
{
    private static readonly string[] Script =
    [
        "Оксана, добрый день! Мы общались на выставке о возвратах. Удобно сейчас?",
        "На какой бюджет вы ориентируетесь?",
        "Что для вас особенно важно при приёмке возвратов?",
        "А что пошло не так в прошлый раз?",
        "Какие другие варианты вы рассматриваете?",
        "Полный пакет на 400 возвратов с вывозом и фото каждой вещи стоит 112 000 рублей за месяц.",
        "Если делать фото только при повреждениях, цена за тот же месяц составит 104 000 рублей.",
        "Если привозите сами, за приёмку и фото повреждений выйдет 88 000 рублей в месяц. Так лучше?",
        "С какой суммой нам сверить расчёт на месяц?",
        "Кто ещё будет согласовывать схему приёмки?",
        "Предлагаю завтра в 11 проверить один пробный возврат. Сверим время в карточке и на складе. Подойдёт?",
        "Спасибо за разговор. До свидания."
    ];

    private sealed record Recording(string Id, string Difficulty, Turn[] Turns);
    private sealed record Turn(string Manager, string Buyer, string Direction, string Detail, int Trust,
        int Irritation, int Patience, int Readiness, int? BudgetRubles, int? OfferRubles);

    [TestCase("novice")]
    [TestCase("standard")]
    [TestCase("advanced")]
    [TestCase("expert")]
    [TestCase("professional")]
    public async Task DecisionsMatchTheRecordedLevel(string difficulty)
    {
        var recording = BuyerRecordedReplayTests.Read<Recording[]>("checked-levels").Single(item => item.Difficulty == difficulty);
        Assert.That(recording.Id, Is.EqualTo("returns-hub"));
        Assert.That(recording.Turns.Select(turn => turn.Manager), Is.EqualTo(Script));
        await using var probe = new BuyerProbe();
        await probe.StartCaseAsync(recording.Id, difficulty);
        var profile = probe.Session.BuyerProfile!;
        foreach (var turn in recording.Turns)
        {
            var decision = BuyerDynamics.Advance(profile, probe.Session.Messages, turn.Manager);
            var state = decision.State;
            var point = $"{difficulty} #{state.Turn}";
            Assert.That(decision.Reaction.ToString(), Is.EqualTo(turn.Direction), point);
            Assert.That(decision.Detail.ToString(), Is.EqualTo(turn.Detail), point);
            Assert.That(state.Trust, Is.EqualTo(turn.Trust), point);
            Assert.That(state.Irritation, Is.EqualTo(turn.Irritation), point);
            Assert.That(state.Patience, Is.EqualTo(turn.Patience), point);
            Assert.That(state.Readiness, Is.EqualTo(turn.Readiness), point);
            Assert.That(state.BudgetRubles, Is.EqualTo(turn.BudgetRubles), point);
            Assert.That(state.OfferRubles, Is.EqualTo(turn.OfferRubles), point);
            probe.Transport.Answer = ProbeTransport.ResponseFor(turn.Buyer);
            await probe.SayAsync(turn.Manager);
            Assert.That(probe.Session.Messages[^2].BuyerState, Is.EqualTo(state), point);
        }
    }
}
