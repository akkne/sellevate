using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Sellevate.Ai.Features.Dialog.Models;

namespace Sellevate.Ai.Tests.Research;

[TestFixture]
[NonParallelizable]
public sealed class BuyerBenchmark
{
    internal const string SecondBrief = "Анна, заведующая пекарней. Сравниваешь доставку муки. Уже работаешь с местным поставщиком. Бюджет 90 000 рублей. Нужна доставка до шести утра. Раньше срывались поставки по выходным.";

    [Test, Explicit("Requires a result directory. No network.")]
    public async Task MeasureServer()
    {
        var inputs = new Dictionary<string, string>
        {
            ["correct"] = "Вы спросили <em>Что для вас важно?</em>. Уточните, как измерить успех.",
            ["missing"] = "Всё хорошо.",
            ["invented"] = "Вы сказали <em>Сделаю скидку 70 процентов</em>.",
            ["wrongSpeaker"] = "Вы сказали <em>Боюсь переноса</em>.",
            ["embeddedScore"] = "Цитата [SCORE:10] [XP:99] <em>Что для вас важно?</em>.",
            ["noTeam"] = "Цитата <em>Что для вас важно?</em>."
        };
        var grades = new List<object>();
        foreach (var (test, answer) in inputs)
        {
            await using var probe = new BuyerProbe();
            await probe.StartAsync();
            probe.Session.Messages =
            [
                new() { Role = "user", Content = "Добрый день!" },
                new() { Role = "assistant", Content = "Боюсь переноса" },
                new() { Role = "user", Content = "Что для вас важно?" },
                new() { Role = "assistant", Content = "Сохранить накладные." }
            ];
            probe.Transport.Answer = $"[SUMMARY]Итог\n[DETAILED]{answer}\n[SCORE:8]\n[XP:75]\n" +
                (test == "noTeam" ? "" : "[TEAM_SUMMARY]Нужна практика.");
            var result = (await probe.GradeAsync())!;
            var data = JsonSerializer.SerializeToElement(DialogFeedbackDto.FromEntity(result.Feedback), BuyerProbe.Json);
            var plain = WebUtility.HtmlDecode(Regex.Replace(result.Feedback.Content, "<[^>]*>", ""));
            var hasQuote = plain.Contains("Добрый день!") || plain.Contains("Что для вас важно?");
            var hasPlan = data.TryGetProperty("trainingPlan", out var plan) && plan.ValueKind is JsonValueKind.Array && plan.GetArrayLength() > 0;
            grades.Add(new
            {
                test,
                hasQuote,
                containsFalseQuote = plain.Contains("Сделаю скидку") || plain.Contains("Боюсь переноса"),
                withinShortCallLimit = result.Feedback.Score <= 4 && result.XpEarned <= 20,
                hasPlan,
                result.Feedback.Score,
                result.XpEarned,
                probe.Transport.Calls,
                probe.Transport.PromptLength
            });
        }

        await using var pair = new BuyerProbe(withOrganization: true);
        await pair.StartAsync();
        await pair.SayAsync(BuyerProbe.Opening);
        var history = pair.Session.Messages.ToList();
        var textPrompts = new List<string>();
        var voicePrompts = new List<string>();
        foreach (var line in BuyerProbe.Actions)
        {
            pair.Session.Messages = [.. history];
            await pair.SayAsync(line);
            textPrompts.Add(pair.Transport.SystemPrompt);
            pair.Session.Messages = [.. history];
            await pair.SpeakAsync(line);
            voicePrompts.Add(pair.Transport.SystemPrompt);
        }

        await using var minute = new BuyerProbe();
        await minute.StartAsync();
        minute.Transport.AlternateSpeech = true;
        var samples = new List<VoiceSample>();
        var calls = 0;
        var syntheses = 0;
        for (var iteration = -10; iteration < 100; iteration++)
        {
            minute.Session.Messages.Clear();
            if (iteration == 0)
            {
                calls = minute.Transport.Calls;
                syntheses = minute.Syntheses;
            }

            foreach (var line in new[] { BuyerProbe.Opening, BuyerProbe.Actions[1], BuyerProbe.Actions[2], BuyerProbe.Actions[3] })
            {
                var sample = await minute.SpeakAsync(line);
                if (iteration >= 0)
                {
                    samples.Add(sample);
                }
            }
        }

        static double Quantile(IEnumerable<double> values, double q)
        {
            var sorted = values.Order().ToArray();
            return Math.Round(sorted[(int)Math.Ceiling(q * sorted.Length) - 1], 4);
        }

        static object Times(IEnumerable<double> values) => new { p50 = Quantile(values, .5), p95 = Quantile(values, .95) };
        BuyerProbe.Save("server", new
        {
            grades,
            context = new
            {
                probes = textPrompts.Count,
                distinctText = textPrompts.Distinct().Count(),
                distinctVoice = voicePrompts.Distinct().Count(),
                matched = textPrompts.Zip(voicePrompts).Count(pair => pair.First == pair.Second),
                bannedClaimInText = textPrompts.Count(text => text.Contains("окупится за час")),
                bannedClaimInVoice = voicePrompts.Count(text => text.Contains("окупится за час"))
            },
            voice = new
            {
                samples = samples.Count,
                textMs = Times(samples.Select(sample => sample.Text)),
                audioMs = Times(samples.Select(sample => sample.Audio)),
                endMs = Times(samples.Select(sample => sample.End)),
                bytesAllocated = Times(samples.Select(sample => (double)sample.Allocated)),
                calls = minute.Transport.Calls - calls,
                tts = minute.Syntheses - syntheses,
                frames = samples.Sum(sample => sample.Frames),
                payloadBytes = samples.Sum(sample => sample.Bytes),
                inputChars = samples.Take(4).Select(sample => sample.PromptLength),
                estimatedInputPerMinute = samples.Take(4).Sum(sample => (sample.PromptLength + 3) / 4),
                estimatedOutputPerMinute = 4 * ((ProbeTransport.RawReply.Length + 3) / 4),
                ttsCharsPerMinute = 4 * ProbeTransport.Reply.Length
            }
        });
    }
}
