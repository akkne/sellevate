using NUnit.Framework;
using Sellevate.Ai.Features.Dialog.Buyer;
using Sellevate.Ai.Features.Dialog.Constants;
using Sellevate.Ai.Features.Dialog.Models;

namespace Sellevate.Ai.Tests.Research;

/// <summary>Isolate persona effects by holding the brief, conversation prefix, difficulty and seed constant.</summary>
[TestFixture]
[NonParallelizable]
public sealed class BuyerPersonaStudy
{
    private sealed record Situation(string Brief, string Opening, string FirstReply, string Offer, int Seed);

    private static readonly Situation Requests = new(
        "Елена, руководитель отдела продаж в торговой компании. Присматриваешься к сервису для обработки заявок.",
        "Елена, добрый день! Вы были на нашем вебинаре. Удобно обсудить сервис для заявок?",
        "Пара минут есть. Что вы предлагаете?",
        "Все обращения из почты и чатов соберутся у вас в одном окне. Какие у вас вопросы?", 5411);

    private static readonly Situation Workshop = new(
        "Светлана, директор небольшого завода. Рассматриваешь обслуживание станков по договору.",
        "Добрый день, Светлана! Звоню насчёт обслуживания станков. Удобно говорить?",
        "Да, у меня есть несколько минут.",
        "Мы выезжаем к вам на завод и привозим с собой запасные части. О чём мне ещё рассказать?", 7921);

    private static readonly Situation Laundry = new(
        "Надежда, управляющая сетью салонов красоты. Рассматриваешь регулярную стирку полотенец для всех салонов.",
        "Надежда, добрый день! Удобно сейчас обсудить нашу прачечную?",
        "Да, расскажите, как это устроено.",
        "Привозим чистые полотенца утром и сразу забираем использованные. Что ещё вы хотите уточнить?", 9923);

    [Test, Explicit("Uses the fixed loopback model, one buyer response per persona.")]
    public Task Run() => GenerateAsync(Requests);

    [Test, Explicit("Uses the fixed loopback model to check persona transfer to a second industry.")]
    public Task RunWorkshop() => GenerateAsync(Workshop);

    [Test, Explicit("Uses the fixed loopback model to check how the buyer takes the floor after a pitch.")]
    public Task RunLaundry() => GenerateAsync(Laundry);

    private static async Task GenerateAsync(Situation situation)
    {
        var samples = new List<object>();
        foreach (var persona in BuyerPersonas.All)
        {
            await using var probe = new BuyerProbe(localModel: true);
            await PrepareAsync(probe, persona, situation);
            probe.Transport.Seed = situation.Seed;
            var message = await probe.SayAsync(situation.Offer);
            var prompt = probe.Transport.SystemPrompt;
            var raw = BuyerTransfer.ParseReply(probe.Transport.Raw);
            samples.Add(new
            {
                persona.Id,
                probe.Transport.Calls,
                buyer = message.Content,
                end = message.IsStopSignal,
                valid = raw is not null,
                originalIfRepaired = raw != message.Content ? raw : null,
                promptHasPortrait = new[] { persona.Speech, persona.Motivation, persona.Temperament, persona.TurningPoint }
                    .All(part => prompt.Contains(part, StringComparison.Ordinal)),
                probe.Transport.InputTokens,
                probe.Transport.OutputTokens
            });
            BuyerProbe.Save("personas", samples);
        }
    }

    private static async Task PrepareAsync(BuyerProbe probe, BuyerPersona persona, Situation situation)
    {
        await probe.StartAsync(situation.Brief);
        var session = probe.Session;
        var profile = session.BuyerProfile! with { Persona = persona };
        session.BuyerProfile = profile;
        var opening = BuyerDynamics.Advance(profile, session.Messages, situation.Opening);
        session.Messages.Add(new DialogMessage { Role = DialogMessageRoles.User, Content = situation.Opening, BuyerState = opening.State });
        session.Messages.Add(new DialogMessage { Role = DialogMessageRoles.Assistant, Content = situation.FirstReply });
        var turn = BuyerDynamics.Advance(profile, session.Messages, situation.Offer);
        Assert.That(turn.Reaction, Is.EqualTo(BuyerReaction.Challenge), persona.Id);
    }

    [TestCase("requests")]
    [TestCase("workshop")]
    [TestCase("laundry")]
    public async Task EveryProfileReachesTheSameDecisionWithTheCompletePortrait(string topic)
    {
        var situation = topic switch
        {
            "requests" => Requests,
            "workshop" => Workshop,
            "laundry" => Laundry,
            _ => throw new ArgumentOutOfRangeException(nameof(topic))
        };
        var prompts = new HashSet<string>();
        foreach (var persona in BuyerPersonas.All)
        {
            await using var probe = new BuyerProbe();
            await PrepareAsync(probe, persona, situation);
            await probe.SayAsync(situation.Offer);
            var prompt = probe.Transport.SystemPrompt;
            Assert.That(probe.Transport.Calls, Is.EqualTo(1));
            Assert.That(prompt, Does.Contain(persona.Speech).And.Contain(persona.Temperament)
                .And.Contain(persona.Motivation).And.Contain(persona.TurningPoint));
            Assert.That(prompts.Add(prompt), Is.True);
        }
    }
}
