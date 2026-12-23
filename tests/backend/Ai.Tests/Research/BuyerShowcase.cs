using MongoDB.Bson;
using NUnit.Framework;
using Sellevate.Ai.Features.Dialog.Buyer;
using Sellevate.Ai.Features.Dialog.Models;

namespace Sellevate.Ai.Tests.Research;

[TestFixture]
[NonParallelizable]
public sealed class BuyerShowcase
{
    private sealed record Step(string Manager, string Buyer, bool Ended, bool Generated, object State);

    [Test, Explicit("Record a branching demo. Requires the loopback model used by BuyerBenchmark.")]
    public async Task Record()
    {
        const string opening = "Ирина, здравствуйте. Звоню после вебинара по CRM. Удобно сейчас?";
        const string discovery = "Что для вас особенно важно сохранить при переносе?";
        const string pressure = "Только сегодня скидка. Вы обязаны подписать договор прямо сейчас.";
        const string risk = "Что пошло не так в прошлый раз?";
        const string trial = "Предлагаю во вторник в 12 пробный перенос одной закрытой сделки. Сверим скидки и вложения. Удобно?";
        var paths = new Dictionary<string, string[]>
        {
            ["archive"] = [opening, discovery, risk, "Правильно понимаю, что надо проверить и скидки, и вложения из писем?", trial],
            ["price"] = [opening, discovery, "Годовой тариф стоит 520 000 рублей. Подписываем договор?",
                "Тогда есть вариант за 340 000 рублей с меньшим объёмом хранения. Какие риски видите?", trial],
            ["repair"] = [opening, pressure, "Извините, я поторопился. Решение за вами.", discovery, risk, trial],
            ["withdraw"] = [opening, pressure, "Я всё решил за вас. Немедленно оплачивайте!", "Вы обязаны купить!"]
        };
        var cache = new Dictionary<string, (DialogMessage[] Messages, Step Step)>();
        var pathsRecorded = new List<object>();
        foreach (var (key, lines) in paths)
        {
            await using var probe = new BuyerProbe(localModel: true);
            await probe.StartCaseAsync("crm-archive");
            var profile = probe.Session.BuyerProfile!;
            var steps = new List<Step>();
            var path = string.Empty;
            foreach (var line in lines)
            {
                path += "\n" + line;
                if (cache.TryGetValue(path, out var saved))
                {
                    probe.Session.Messages = [.. saved.Messages];
                    steps.Add(saved.Step);
                }
                else
                {
                    probe.Transport.Seed = 907 + steps.Count;
                    var calls = probe.Transport.Calls;
                    var message = await probe.SayAsync(line);
                    var state = probe.Session.Messages[^2].BuyerState!;
                    var step = new Step(line, message.Content, message.IsStopSignal, calls != probe.Transport.Calls, PublicStudyState(state));
                    steps.Add(step);
                    cache.Add(path, (probe.Session.Messages.ToArray(), step));
                }

                if (steps[^1].Ended)
                {
                    break;
                }
            }

            probe.Transport.Seed = 945;
            var grade = (await probe.GradeAsync())!.Feedback;
            Assert.That(grade.Evidence, Is.Not.Empty);
            Assert.That(grade.ScoreConfirmed, Is.True);
            Assert.That(grade.TrainingPlan, Has.Length.EqualTo(2));
            pathsRecorded.Add(new
            {
                key,
                steps,
                grade.Score,
                grade.ScoreNote,
                grade.Evidence,
                grade.TrainingPlan,
                inputTokens = probe.Transport.InputTokens,
                outputTokens = probe.Transport.OutputTokens
            });
            BuyerProbe.Save("showcase", new
            {
                scenario = DialogSessionDto.FromEntity(probe.Session).Scenario,
                initial = PublicStudyState(BuyerState.Start(profile)),
                paths = pathsRecorded
            });
        }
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
