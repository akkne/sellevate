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
    internal const string Brief = "Елена, руководитель отдела продаж в торговой компании. Присматриваешься к сервису для обработки заявок.";
    internal const string Opening = "Елена, добрый день! Вы были на нашем вебинаре. Удобно обсудить сервис для заявок?";
    internal const string FirstReply = "Пара минут есть. Что вы предлагаете?";
    internal const string Offer = "Все обращения из почты и чатов соберутся у вас в одном окне. Какие у вас вопросы?";

    [Test, Explicit("Uses the fixed loopback model, one buyer response per persona.")]
    public async Task Run()
    {
        var samples = new List<object>();
        foreach (var persona in BuyerPersonas.All)
        {
            await using var probe = new BuyerProbe(localModel: true);
            await PrepareAsync(probe, persona);
            probe.Transport.Seed = 5411;
            var message = await probe.SayAsync(Offer);
            var prompt = probe.Transport.SystemPrompt;
            var raw = BuyerTransfer.ParseReply(probe.Transport.Raw);
            samples.Add(new
            {
                persona.Id,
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

    internal static async Task PrepareAsync(BuyerProbe probe, BuyerPersona persona)
    {
        await probe.StartAsync(Brief);
        var session = probe.Session;
        var profile = session.BuyerProfile! with { Persona = persona };
        session.BuyerProfile = profile;
        var opening = BuyerDynamics.Advance(profile, session.Messages, Opening);
        session.Messages.Add(new DialogMessage { Role = DialogMessageRoles.User, Content = Opening, BuyerState = opening.State });
        session.Messages.Add(new DialogMessage { Role = DialogMessageRoles.Assistant, Content = FirstReply });
        var turn = BuyerDynamics.Advance(profile, session.Messages, Offer);
        Assert.That(turn.Reaction, Is.EqualTo(BuyerReaction.Challenge), persona.Id);
    }

    [Test]
    public async Task EveryProfileReachesTheSameDecisionWithTheCompletePortrait()
    {
        var prompts = new HashSet<string>();
        foreach (var persona in BuyerPersonas.All)
        {
            await using var probe = new BuyerProbe();
            await PrepareAsync(probe, persona);
            await probe.SayAsync(Offer);
            var prompt = probe.Transport.SystemPrompt;
            Assert.That(probe.Transport.Calls, Is.EqualTo(1));
            Assert.That(prompt, Does.Contain(persona.Speech).And.Contain(persona.Temperament)
                .And.Contain(persona.Motivation).And.Contain(persona.TurningPoint));
            Assert.That(prompts.Add(prompt), Is.True);
        }
    }
}
