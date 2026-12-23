using System.Text.Json;
using MongoDB.Bson;
using NUnit.Framework;
using Sellevate.Ai.Features.Dialog.Buyer;

namespace Sellevate.Ai.Tests.Research;

[TestFixture]
[NonParallelizable]
public sealed class BuyerShowcase
{
    private sealed record Recording(JsonElement Initial, Branch[] Paths);
    private sealed record Branch(string Key, Step[] Steps);
    private sealed record Step(string Manager, string Buyer, bool Ended, bool Generated, JsonElement State);

    [TestCase("archive")]
    [TestCase("price")]
    [TestCase("repair")]
    [TestCase("withdraw")]
    public async Task DemoShowsTheRealDecisionsAtEveryStep(string key)
    {
        var recording = BuyerRecordedReplayTests.Read<Recording>("showcase");
        var branch = recording.Paths.Single(item => item.Key == key);
        await using var probe = new BuyerProbe();
        await probe.StartCaseAsync("crm-archive");
        VerifyState(BuyerState.Start(probe.Session.BuyerProfile!), recording.Initial, key);
        Assert.That(branch.Steps, Is.Not.Empty);
        foreach (var step in branch.Steps)
        {
            probe.Transport.Answer = ProbeTransport.ResponseFor(step.Buyer, step.Ended);
            var calls = probe.Transport.Calls;
            var answer = await probe.SayAsync(step.Manager);
            Assert.That(answer.Content, Is.EqualTo(step.Buyer));
            Assert.That(answer.IsStopSignal, Is.EqualTo(step.Ended));
            Assert.That(probe.Transport.Calls - calls, Is.EqualTo(step.Generated ? 1 : 0));
            VerifyState(probe.Session.Messages[^2].BuyerState!, step.State, key);
        }
    }

    private static void VerifyState(BuyerState state, JsonElement expected, string key)
    {
        var actual = JsonSerializer.SerializeToElement(PublicStudyState(state), BuyerProbe.Json);
        Assert.That(JsonElement.DeepEquals(actual, expected), Is.True, $"{key} #{state.Turn}: {actual} vs {expected}");
    }

    private static object PublicStudyState(BuyerState state) => new
    {
        state.Trust,
        state.Interest,
        state.Irritation,
        state.Patience,
        state.BudgetRubles,
        state.Urgency,
        state.Readiness,
        state.Loyalty,
        state.NeedClarity,
        state.PastImpact
    };

    [Test, Explicit("Measure BSON size in memory. No network.")]
    public async Task MeasureStorage()
    {
        var profiles = new List<int>();
        var reports = new List<int>();
        var states = new List<int>();
        var rawRequests = new List<int>();
        var storage = new List<int>();
        foreach (var scenario in BuyerScenarios.All)
        {
            await using var probe = new BuyerProbe();
            await probe.StartCaseAsync(scenario.Id);
            var active = probe.Session;
            var profile = active.BuyerProfile!;
            var frozen = active.ToBson().Length;
            active.BuyerProfile = null;
            profiles.Add(frozen - active.ToBson().Length);
            active.BuyerProfile = profile;
            foreach (var line in new[] { "Удобно говорить?", "Что для вас важно?", "Что пошло не так в прошлый раз?", "Какой у вас бюджет?" })
            {
                await probe.SayAsync(line);
                var manager = active.Messages[^2];
                var snapshot = manager.BuyerState;
                var encoded = manager.ToBson().Length;
                manager.BuyerState = null;
                states.Add(encoded - manager.ToBson().Length);
                manager.BuyerState = snapshot;
                rawRequests.Add(probe.Transport.PromptLength);
            }

            probe.Transport.Answer = """{"score":6,"confidence":14,"structure":16,"objection":15,"goal":10,"evidence":[0,2,4]}""";
            var report = (await probe.GradeAsync())!.Feedback;
            active.Feedback = report;
            var complete = active.ToBson().Length;
            storage.Add(complete);
            report.Evidence = [];
            report.TrainingPlan = [];
            report.ScoreConfirmed = null;
            reports.Add(complete - active.ToBson().Length);
        }

        static object Stats(List<int> data) => new { min = data.Min(), mean = Math.Round(data.Average(), 1), max = data.Max() };
        BuyerProbe.Save("storage", new
        {
            cases = profiles.Count,
            profileBytes = Stats(profiles),
            stateBytesPerTurn = Stats(states),
            reportFieldsBytes = Stats(reports),
            entireFourTurnDocumentBytes = Stats(storage),
            catalogInputCharactersPerTurn = Stats(rawRequests)
        });
    }
}
