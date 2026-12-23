using NUnit.Framework;
using Sellevate.Ai.Features.Dialog.Buyer;

namespace Sellevate.Ai.Tests.Research;

/// <summary>Hold the brief, seller, offers and seed constant. Distinguish the controller's intent from what was actually said.</summary>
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

    [Test, Explicit("Exercise the same longer script at all levels on the loopback model.")]
    public async Task Run()
    {
        var samples = new List<object>();
        foreach (var difficulty in new[] { "novice", "standard", "advanced", "expert", "professional" })
        {
            await using var probe = new BuyerProbe(localModel: true);
            await probe.StartCaseAsync("returns-hub", difficulty);
            var profile = probe.Session.BuyerProfile!;
            var turns = new List<object>();
            foreach (var line in Script)
            {
                var decision = BuyerDynamics.Advance(profile, probe.Session.Messages, line);
                probe.Transport.Seed = 4200 + turns.Count;
                var before = probe.Transport.Calls;
                var message = await probe.SayAsync(line);
                var state = probe.Session.Messages[^2].BuyerState!;
                Assert.That(state, Is.EqualTo(decision.State));
                var generated = probe.Transport.Calls != before;
                var raw = generated ? BuyerTransfer.ParseReply(probe.Transport.Raw) : null;
                turns.Add(new
                {
                    manager = line,
                    buyer = message.Content,
                    end = message.IsStopSignal,
                    generated,
                    valid = generated ? raw is not null : (bool?)null,
                    originalIfRepaired = raw != message.Content ? raw : null,
                    direction = decision.Reaction.ToString(),
                    detail = decision.Detail.ToString(),
                    state.Trust,
                    state.Irritation,
                    state.Patience,
                    state.Readiness,
                    state.BudgetRubles,
                    state.OfferRubles,
                    inputTokens = generated ? probe.Transport.InputTokens : 0,
                    outputTokens = generated ? probe.Transport.OutputTokens : 0
                });
                if (message.IsStopSignal)
                {
                    break;
                }
            }

            probe.Transport.Seed = 4300;
            var grade = (await probe.GradeAsync())!.Feedback;
            samples.Add(new
            {
                id = profile.Scenario!.Id,
                difficulty,
                turns,
                grade.Score,
                grade.ScoreConfirmed,
                grade.Evidence,
                grade.TrainingPlan
            });
            BuyerProbe.Save("levels", samples);
        }
    }
}
