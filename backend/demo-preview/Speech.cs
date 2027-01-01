using System.Security.Cryptography;
using System.Text;
using Sellevate.Ai.Common.Constants;
using Sellevate.Ai.Features.Transcription.Services.Abstract;
using Sellevate.Ai.Features.Voice.Services.Abstract;
using Sellevate.Demo.Infrastructure;

namespace Sellevate.Demo;

internal sealed record Utterance(string Industry, int Index, string Text, string Signature);

/// <summary>Only synthesizes signed Astra replies from this session and streams the audio without storage.</summary>
internal sealed class Speech
{
    private readonly byte[] _key = RandomNumberGenerator.GetBytes(32);
    internal static readonly bool Managed = AiSecretPlaceholders.IsRealSecret(Environment.GetEnvironmentVariable("DEMO_TRANSCRIPTION_KEY"));

    public string Sign(string industry, int index, string text) => Convert.ToHexString(
        HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes($"{industry}\n{index}\n{text}")));

    public async Task<IResult> Render(Utterance line, ITtsRouter router, Meter meter, Library library, CancellationToken token)
    {
        var scenario = Library.Select(library.Get(line.Industry, meter), line.Index);
        if (!Library.Valid(line.Text, 900) || line.Signature?.Length != 64 || !CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(Sign(line.Industry, line.Index, line.Text)), Encoding.UTF8.GetBytes(line.Signature)))
        {
            throw new InvalidExercise();
        }
        if (!router.IsConfigured)
        {
            return Results.StatusCode(503);
        }
        var reserved = Math.Max(3, (line.Text.Length + 7) / 8);
        await meter.ReserveVoiceSecondsAsync(reserved, token);
        var actual = 0;
        try
        {
            var audio = await router.SynthesizeSpeechAsync(line.Text, scenario.Voice, token);
            actual = (int)Math.Ceiling((audio.Length - 44) / 88200d);
            return Results.Stream(audio, "audio/wav");
        }
        finally
        {
            meter.SettleVoice(reserved, actual);
        }
    }

    public static async Task<IResult> Transcribe(string industry, HttpRequest request, ITranscriptionService transcriber,
        Library library, Meter meter, CancellationToken token)
    {
        library.Get(industry, meter);
        if (!Managed)
        {
            return Results.StatusCode(503);
        }
        using var buffer = new MemoryStream();
        await request.Body.CopyToAsync(buffer, token);
        var wav = buffer.ToArray();
        if (wav.Length is < 12844 or > 960044 || wav.Length % 2 != 0 ||
            !wav.AsSpan(0, 4).SequenceEqual("RIFF"u8) || BitConverter.ToInt32(wav, 4) != wav.Length - 8 ||
            !wav.AsSpan(8, 8).SequenceEqual("WAVEfmt "u8) || BitConverter.ToInt32(wav, 16) != 16 ||
            BitConverter.ToUInt16(wav, 20) != 1 || BitConverter.ToUInt16(wav, 22) != 1 ||
            BitConverter.ToInt32(wav, 24) != 16000 || BitConverter.ToInt32(wav, 28) != 32000 ||
            BitConverter.ToUInt16(wav, 32) != 2 || BitConverter.ToUInt16(wav, 34) != 16 ||
            !wav.AsSpan(36, 4).SequenceEqual("data"u8) || BitConverter.ToInt32(wav, 40) != wav.Length - 44)
        {
            throw new InvalidExercise();
        }
        await meter.ReserveVoiceSecondsAsync((wav.Length - 44 + 31999) / 32000, token);
        buffer.Position = 0;
        var result = await transcriber.TranscribeAsync(buffer, "answer.wav", token);
        return Results.Ok(new { text = result.Text });
    }
}
