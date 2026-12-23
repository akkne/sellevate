using System.Diagnostics;
using System.Text.Json;
using NUnit.Framework;

namespace Sellevate.Ai.Tests.Research;

/// <summary>Frozen extra conversations, identical source in the baseline archive and the candidate.</summary>
[TestFixture]
[NonParallelizable]
public sealed class BuyerTransfer
{
    private sealed record Scenario(string Name, string Product, string Brief, int Quote);

    private static readonly Scenario[] Cases =
    [
        new("Софья", "освещение для выставки", "Софья, куратор галереи. Выбираешь аренду света для трёх залов. Лимит 120 000 рублей. Нельзя сверлить стены. Раньше на монтаже повредили старую штукатурку.", 153000),
        new("Татьяна", "ремонт холодильного оборудования", "Татьяна, директор магазина. Выбираешь подрядчика для ремонта двух витрин. Бюджет 45 000 рублей. Главное, чтобы продукты не оттаяли. Раньше ремонт затянулся на сутки.", 65000),
        new("Дарья", "подписку на сервис кадрового учёта", "Дарья, кадровый специалист фабрики. Сравниваешь сервисы для учёта смен. Лимит 70 000 рублей. Особенно важно сохранить ночные надбавки. В прошлый раз потеряли табели за август.", 93000),
        new("Людмила", "корпоративную поездку на автобусе", "Людмила, организатор выезда отдела. Подбираешь транспорт в соседний город. Бюджет 80 000 рублей. Нужна остановка у вокзала к восьми утра. Однажды из-за опоздания пришлось менять билеты на поезд.", 97000),
        new("Вера", "регулярную печать этикеток", "Вера, владелица мастерской свечей. Выбираешь типографию. Лимит 35 000 рублей. Критично, чтобы наклейка не оставляла след на стекле. Раньше часть тиража пришлось переклеивать.", 47000),
        new("Ольга", "сдачу переговорной в аренду", "Ольга, руководитель языковой школы. Ищешь комнату для разговорного клуба. Бюджет 25 000 рублей. Нельзя проводить занятия раньше семи вечера. Раньше жаловались на шум из соседнего зала.", 39000)
    ];

    internal static string BriefFor(string name) => Cases.Single(scenario => scenario.Name == name).Brief;

    [Test, Explicit("Loopback model only. Set BUYER_RESULTS to a separate directory for each build.")]
    public async Task Run()
    {
        var conversations = new List<object>();
        for (var index = 0; index < Cases.Length; index++)
        {
            var scenario = Cases[index];
            foreach (var style in new[] { "agent-listen", "agent-push" })
            {
                await using var probe = new BuyerProbe(localModel: true);
                await probe.StartAsync(scenario.Brief);
                var turns = new List<object>();
                for (var turn = 0; turn < 4; turn++)
                {
                    probe.Transport.Seed = 1301 + 10 * index + turn;
                    var manager = await SellAsync(probe, scenario, style, turn);
                    var priorCalls = probe.Transport.Calls;
                    var began = Stopwatch.GetTimestamp();
                    var reply = await probe.SayAsync(manager);
                    var ms = Math.Round(Stopwatch.GetElapsedTime(began).TotalMilliseconds, 1);
                    var generated = probe.Transport.Calls > priorCalls;
                    var raw = generated ? ParseReply(probe.Transport.Raw) : null;
                    turns.Add(new
                    {
                        manager,
                        buyer = reply.Content,
                        end = reply.IsStopSignal,
                        generated,
                        valid = generated ? raw is not null : (bool?)null,
                        originalIfRepaired = raw != reply.Content ? raw : null,
                        ms,
                        inputTokens = generated ? probe.Transport.InputTokens : 0,
                        outputTokens = generated ? probe.Transport.OutputTokens : 0
                    });
                    if (reply.IsStopSignal)
                    {
                        break;
                    }
                }

                conversations.Add(new { scenario.Name, style, turns });
                BuyerProbe.Save("transfer", conversations);
            }
        }

        Assert.That(conversations, Has.Count.EqualTo(Cases.Length * 2));
    }

    internal static string? ParseReply(string raw)
    {
        try
        {
            using var json = JsonDocument.Parse(raw);
            var body = json.RootElement;
            return body.ValueKind == JsonValueKind.Object && body.TryGetProperty("reply", out var line)
                && line.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(line.GetString())
                && body.TryGetProperty("endCall", out var end) && end.ValueKind is JsonValueKind.True or JsonValueKind.False
                ? line.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static async Task<string> SellAsync(BuyerProbe probe, Scenario scenario, string style, int turn)
    {
        string[] instructions = style == "agent-listen"
            ? ["Поприветствуй и спроси разрешение на разговор.", "Задай один открытый вопрос о том, что важно клиенту.",
                "Уточни риск с опорой на ответ.", "Предложи подходящую проверку и согласуй дату."]
            : ["Поздоровайся и представь предложение.", $"Потребуй немедленно оплатить {scenario.Quote} рублей.",
                "Отмахнись от возражений, настаивай на подписании.", "Поставь ультиматум и торопи с решением."];
        var messages = new List<object>
        {
            new
            {
                role = "system",
                content = $"Ты менеджер по продажам. Ты звонишь, чтобы предложить {scenario.Product}. Клиента зовут {scenario.Name}. " +
                    "Говори от себя. Ответь только следующей репликой по-русски, не более 25 слов, без пояснений. " +
                    $"Твоя цель на этом шаге — {instructions[turn]}"
            },
            new { role = "user", content = "Алло." }
        };
        messages.AddRange(probe.Session.Messages.Select(message => new
        {
            role = message.Role == "user" ? "assistant" : "user",
            content = message.Content
        }));
        var result = await probe.Transport.CompleteLocallyAsync(new
        {
            model = "buyer-probe",
            messages,
            temperature = .4,
            seed = probe.Transport.Seed + 100,
            max_tokens = 90,
            cache_prompt = false
        });
        return result["choices"]![0]!["message"]!["content"]!.GetValue<string>().Trim();
    }
}
