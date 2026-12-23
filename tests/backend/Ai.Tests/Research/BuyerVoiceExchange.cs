using System.Buffers.Binary;
using System.Diagnostics;
using NUnit.Framework;
using Sellevate.Ai.Features.Voice.Services.Abstract;

namespace Sellevate.Ai.Tests.Research;

/// <summary>Exercise the real SSE decoder and local speech synthesis without playing or retaining audio.</summary>
[TestFixture]
[NonParallelizable]
public sealed class BuyerVoiceExchange
{
    [Test, Explicit("Requires a loopback model on 127.0.0.1:49387 and the local macOS voice Milena.")]
    public async Task Run()
    {
        if (!OperatingSystem.IsMacOS())
        {
            Assert.Ignore("The optional local speech probe requires macOS.");
        }

        var speech = new LocalSpeech();
        await using (var warm = new BuyerProbe(localModel: true, speech: speech))
        {
            await warm.StartAsync();
            await warm.SpeakAsync(BuyerProbe.Opening);
        }

        var samples = new List<object>();
        foreach (var style in new[] { "discovery", "pressure" })
        {
            var actions = BuyerProbe.Actions;
            string[] lines = style == "discovery"
                ? [BuyerProbe.Opening, actions[1], actions[2], actions[3]]
                : [BuyerProbe.Opening, actions[0], "Я уже всё решил за вас. Немедленно оплачивайте!", "Вы обязаны купить!"];
            await using var probe = new BuyerProbe(localModel: true, speech: speech);
            await probe.StartAsync();
            for (var index = 0; index < lines.Length; index++)
            {
                probe.Transport.Seed = 719 + index;
                var before = probe.Transport.Calls;
                var voices = speech.Calls;
                var sample = await probe.SpeakAsync(lines[index]);
                var reply = probe.Session.Messages[^1];
                Assert.That(speech.Calls - voices, Is.EqualTo(1));
                Assert.That(speech.Spoken, Is.EqualTo(reply.Content.Trim()));
                Assert.That(sample.Audio, Is.GreaterThanOrEqualTo(sample.Text));
                Assert.That(speech.Seconds, Is.Positive);
                samples.Add(new
                {
                    style,
                    manager = lines[index],
                    buyer = reply.Content,
                    end = reply.IsStopSignal,
                    generated = probe.Transport.Calls > before,
                    calls = probe.Transport.Calls - before,
                    tts = speech.Calls - voices,
                    ttsChars = speech.Spoken.Length,
                    speech.Seconds,
                    speech.SynthesisMs,
                    textMs = Math.Round(sample.Text, 1),
                    audioMs = Math.Round(sample.Audio, 1),
                    endMs = Math.Round(sample.End, 1),
                    sample.Frames,
                    sample.Bytes
                });
                BuyerProbe.Save("speech", samples);
                if (reply.IsStopSignal)
                {
                    break;
                }
            }
        }
    }

    private sealed class LocalSpeech : ITtsRouter
    {
        public bool IsConfigured => true;
        public string Spoken { get; private set; } = "";
        public double Seconds { get; private set; }
        public double SynthesisMs { get; private set; }
        public int Calls { get; private set; }

        public async Task<Stream> SynthesizeSpeechAsync(string text, string? modeVoiceId, CancellationToken cancellationToken = default)
        {
            var began = Stopwatch.GetTimestamp();
            var folder = Directory.CreateTempSubdirectory("buyer-speech-");
            var input = Path.Combine(folder.FullName, "words.txt");
            var wave = Path.Combine(folder.FullName, "audio.wav");
            try
            {
                await File.WriteAllTextAsync(input, text, cancellationToken);
                var command = new ProcessStartInfo("/usr/bin/say")
                {
                    UseShellExecute = false,
                    ArgumentList = { "-v", "Milena", "-o", wave, "--data-format=LEI16@22050", "-f", input }
                };
                using var process = Process.Start(command) ?? throw new InvalidOperationException("Could not start speech synthesis.");
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                limit.CancelAfter(TimeSpan.FromSeconds(45));
                try
                {
                    await process.WaitForExitAsync(limit.Token);
                }
                catch (OperationCanceledException)
                {
                    if (!process.HasExited)
                    {
                        process.Kill();
                    }

                    throw;
                }

                if (process.ExitCode != 0)
                {
                    throw new InvalidOperationException("Local speech synthesis failed.");
                }

                var bytes = await File.ReadAllBytesAsync(wave, cancellationToken);
                Seconds = ReadDuration(bytes);
                SynthesisMs = Math.Round(Stopwatch.GetElapsedTime(began).TotalMilliseconds, 1);
                Calls++;
                Spoken = text;
                return new MemoryStream(bytes, writable: false);
            }
            finally
            {
                folder.Delete(recursive: true);
            }
        }

        private static double ReadDuration(ReadOnlySpan<byte> wave)
        {
            if (wave.Length < 44 || !wave[..4].SequenceEqual("RIFF"u8) || !wave.Slice(8, 4).SequenceEqual("WAVE"u8))
            {
                throw new InvalidDataException("Expected RIFF/WAVE.");
            }

            var rate = 0;
            for (var offset = 12; offset + 8 <= wave.Length;)
            {
                var chunk = wave[offset..];
                var size = BinaryPrimitives.ReadInt32LittleEndian(chunk[4..]);
                if (size < 0 || size > chunk.Length - 8)
                {
                    break;
                }

                if (chunk[..4].SequenceEqual("fmt "u8) && size >= 16)
                {
                    rate = BinaryPrimitives.ReadInt32LittleEndian(chunk[16..]);
                }

                if (chunk[..4].SequenceEqual("data"u8) && rate == 44100)
                {
                    return Math.Round((double)size / rate, 3);
                }

                offset += 8 + size + size % 2;
            }

            throw new InvalidDataException("Missing mono 22.05 kHz PCM audio.");
        }
    }
}
