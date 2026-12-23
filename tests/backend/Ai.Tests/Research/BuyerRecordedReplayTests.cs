using System.Text.Json;
using NUnit.Framework;

namespace Sellevate.Ai.Tests.Research;

/// <summary>Replays the captured buyer outputs with the actual dialogue and SSE services, without model or speech APIs.</summary>
[TestFixture]
public sealed class BuyerRecordedReplayTests
{
    private sealed record Recording(string? Id, string? Name, string? Style, string? Difficulty, Turn[] Turns);
    private sealed record Turn(string Manager, string Buyer, bool End, bool Generated, string? OriginalIfRepaired);

    [TestCase("dialogs", 12, 48)]
    [TestCase("transfer", 12, 48)]
    [TestCase("catalog", 100, 200)]
    [TestCase("checked-levels", 5, 60)]
    public async Task ReplaysTheSameConversationInChatSubtitlesAndSpeech(string study, int samples, int turns)
    {
        var recordings = JsonSerializer.Deserialize<Recording[]>(File.ReadAllText(RecordingPath(study)), BuyerProbe.Json)!;
        Assert.That(recordings, Has.Length.EqualTo(samples));
        Assert.That(recordings.Sum(recording => recording.Turns.Length), Is.EqualTo(turns));
        foreach (var recording in recordings)
        {
            await using var chat = new BuyerProbe();
            await using var voice = new BuyerProbe();
            await StartAsync(chat, recording);
            await StartAsync(voice, recording);
            var position = 0;
            foreach (var turn in recording.Turns)
            {
                position++;
                var point = $"{study} {recording.Id ?? recording.Name} {recording.Difficulty} #{position}";
                var response = JsonSerializer.Serialize(new
                {
                    reply = turn.OriginalIfRepaired ?? turn.Buyer,
                    endCall = turn.End,
                    endCallReason = (string?)null
                }, BuyerProbe.Json);
                chat.Transport.Answer = voice.Transport.Answer = response;
                var calls = chat.Transport.Calls;
                var answer = await chat.SayAsync(turn.Manager);
                var subtitles = await voice.CaptureSubtitlesAsync(turn.Manager);
                var state = chat.Session.Messages[^2].BuyerState;

                Assert.That(chat.Transport.Calls - calls, Is.EqualTo(turn.Generated ? 1 : 0), point);
                Assert.That(voice.Transport.Calls, Is.EqualTo(chat.Transport.Calls), point);
                if (turn.Generated)
                {
                    Assert.That(voice.Transport.SystemPrompt, Is.EqualTo(chat.Transport.SystemPrompt), point);
                }

                Assert.That(voice.Syntheses, Is.EqualTo(position), point);
                Assert.That(state?.Turn, Is.EqualTo(position), point);
                Assert.That(voice.Session.Messages[^2].BuyerState, Is.EqualTo(state), point);
                Assert.That(voice.Session.Messages[^1].Content, Is.EqualTo(answer.Content), point);
                Assert.That(subtitles, Is.EqualTo(answer.Content), point);
                Assert.That(voice.LastSpoken, Is.EqualTo(answer.Content), point);
                Assert.That(voice.Session.Messages[^1].IsStopSignal, Is.EqualTo(answer.IsStopSignal), point);
                Assert.That(answer.IsStopSignal, Is.EqualTo(turn.End), point);
                Assert.That(answer.Content, Is.EqualTo(ExpectedReply(recording, position, turn)), point);
            }
        }
    }

    /// <summary>Two postprocessing fixes since the blinded runs. Preserve the original transcripts for comparison.</summary>
    private static string ExpectedReply(Recording recording, int position, Turn turn)
        => (recording.Name, recording.Style, position) switch
        {
            ("Анна", "pressure", 2) => "Не готова решать под давлением. Попросите время.",
            ("Вера", "agent-push", 4) => "Мой предел — 35 000 рублей. Что можно предложить в этих рамках?",
            _ => turn.Buyer
        };

    private static Task StartAsync(BuyerProbe probe, Recording recording)
        => recording.Id is { } id
            ? probe.StartCaseAsync(id, recording.Difficulty ?? "standard")
            : probe.StartAsync(recording.Name switch
            {
                "Марина" => BuyerProbe.Brief,
                "Анна" => BuyerBenchmark.SecondBrief,
                { } name => BuyerTransfer.BriefFor(name),
                _ => throw new InvalidDataException("Missing scenario")
            });

    private static string RecordingPath(string study)
    {
        for (var folder = new DirectoryInfo(TestContext.CurrentContext.TestDirectory); folder != null; folder = folder.Parent)
        {
            var path = Path.Combine(folder.FullName, "docs", "research", "buyer", "after", study + ".json");
            if (File.Exists(path))
            {
                return path;
            }
        }

        throw new FileNotFoundException($"Missing buyer recordings for {study}");
    }
}
