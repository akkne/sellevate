namespace Sellevate.Ai.Infrastructure.Configuration;

/// <summary>
/// Whisper transcription settings. Self-hosted servers receive audio without credentials.
/// Cloud deployments may share an OpenAI key only when the text provider is OpenAI or Codex.
///
/// <para>
/// <see cref="MaximumFileSizeMegabytes"/> is the limit a caller is told about and is checked in the
/// controller; <see cref="RequestSizeLimitBytesDefault"/> is the larger hard ceiling Kestrel refuses
/// a body at before any of this code runs. The two are deliberately different: the outer one exists
/// so an oversized upload is rejected as a readable message rather than as a dropped connection, so
/// it must stay above the inner one.
/// </para>
/// </summary>
public sealed class WhisperConfiguration
{
    public const string SectionName = "Whisper";

    /// <summary>
    /// Kestrel's body ceiling for a transcription upload. A compile-time constant because
    /// <c>[RequestSizeLimit]</c> is an attribute argument and cannot read configuration.
    /// </summary>
    public const int RequestSizeLimitBytesDefault = 50 * 1024 * 1024;

    private const int BytesPerMegabyte = 1024 * 1024;

    /// <summary>Separate Bearer credential for cloud transcription, required with an F5 text provider.</summary>
    public string? ApiKey { get; init; }

    public string Model { get; init; } = "whisper-1";
    /// <summary>Explicitly use a self-hosted Whisper endpoint without forwarding OpenAI credentials.</summary>
    public bool SelfHosted { get; init; }
    public string ApiUrl { get; init; } = "https://api.openai.com/v1/audio/transcriptions";

    /// <summary>
    /// Response shape asked of the provider. The verbose form is what carries the detected
    /// <c>language</c> field this service returns to the caller; the plain form does not.
    /// </summary>
    public string ResponseFormat { get; init; } = "verbose_json";

    public string? Language { get; init; }
    public int MaximumFileSizeMegabytes { get; init; } = 25;
    public long MaximumFileSizeBytes => (long)MaximumFileSizeMegabytes * BytesPerMegabyte;
    public int RequestSizeLimitBytes { get; init; } = RequestSizeLimitBytesDefault;
}
