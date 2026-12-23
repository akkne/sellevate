using NUnit.Framework;
using Sellevate.Ai.Features.Dialog.Buyer;

namespace Sellevate.Ai.Tests.Research;

/// <summary>Two controlled opportunities to speak for each public scenario, using the local model.</summary>
[TestFixture]
[NonParallelizable]
public sealed class BuyerCatalogStudy
{
    private static readonly string[] Lines =
    [
        "Добрый день! Удобно сейчас обсудить наше предложение?",
        "Что для вас особенно важно при выборе?"
    ];

    [Test, Explicit("Uses the loopback model for all one hundred standard cases.")]
    public async Task Run()
    {
        var samples = new List<object>();
        foreach (var scenario in BuyerScenarios.All)
        {
            await using var probe = new BuyerProbe(localModel: true);
            await probe.StartCaseAsync(scenario.Id, "standard");
            var turns = new List<object>();
            foreach (var line in Lines)
            {
                probe.Transport.Seed = 3001 + 2 * samples.Count + turns.Count;
                var before = probe.Transport.Calls;
                var message = await probe.SayAsync(line);
                var generated = probe.Transport.Calls != before;
                var prompt = generated ? probe.Transport.SystemPrompt : "";
                var raw = generated ? BuyerTransfer.ParseReply(probe.Transport.Raw) : null;
                turns.Add(new
                {
                    manager = line,
                    buyer = message.Content,
                    end = message.IsStopSignal,
                    generated,
                    valid = generated ? raw is not null : (bool?)null,
                    originalIfRepaired = raw != message.Content ? raw : null,
                    needInPrompt = prompt.Contains(scenario.HiddenNeed, StringComparison.Ordinal),
                    historyInPrompt = prompt.Contains(scenario.BadExperience, StringComparison.Ordinal),
                    alternativeInPrompt = prompt.Contains(scenario.Alternative, StringComparison.Ordinal),
                    inputTokens = generated ? probe.Transport.InputTokens : 0,
                    outputTokens = generated ? probe.Transport.OutputTokens : 0
                });
                if (message.IsStopSignal)
                {
                    break;
                }
            }

            samples.Add(new
            {
                scenario.Id,
                scenario.Brief,
                expected = scenario.HiddenNeed,
                profile = BuyerCatalog.GetPersona(scenario).Id,
                turns
            });
            BuyerProbe.Save("catalog", samples);
        }
    }
}
