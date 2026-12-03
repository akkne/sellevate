using Sellevate.Ai.Features.Transcription.Models;

namespace Sellevate.Ai.Features.Transcription.Services.Abstract;

/// <summary>
/// Speech-to-text for an audio stream the caller owns.
/// </summary>
public interface ITranscriptionService
{
    /// <summary>
    /// Transcribes <paramref name="audioStream"/>. <paramref name="fileName"/> is not read from disk —
    /// only its extension is, to pick the MIME type the upload is labelled with, so it must carry the
    /// real format of the bytes.
    ///
    /// <para>
    /// Throws <see cref="InvalidOperationException"/> when the managed provider has no key,
    /// rejects the upload, or returns an unreadable response. A self-hosted endpoint uses no provider key.
    /// </para>
    /// </summary>
    Task<TranscriptionResult> TranscribeAsync(
        Stream audioStream,
        string fileName,
        CancellationToken cancellationToken = default);
}
