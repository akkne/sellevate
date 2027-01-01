namespace Sellevate.Ai.Common.Constants;

/// <summary>
/// Names shared by the module's HTTP client registrations and provider adapters.
/// An unknown name returns a default <see cref="HttpClient"/> without the configured
/// timeout or base address. Each provider also requires its own authentication header.
/// </summary>
public static class AiProviderHttpConstants
{
    /// <summary>Named client for OpenAI-compatible chat completions.</summary>
    public const string OpenAiClientName = "OpenAI";

    /// <summary>Dedicated transcription client. Never shares the text provider's HTTP handler.</summary>
    public const string WhisperClientName = "Whisper";

    /// <summary>Named client for Yandex SpeechKit synthesis.</summary>
    public const string FishAudioClientName = "FishAudio";
    public const string YandexTtsClientName = "YandexTts";

    public const string AuthorizationHeaderName = "Authorization";

    /// <summary>Scheme standard OpenAI expects in <c>Authorization</c>.</summary>
    public const string BearerScheme = "Bearer";

    /// <summary>Scheme Yandex SpeechKit expects in <c>Authorization</c>.</summary>
    public const string YandexApiKeyScheme = "Api-Key";

    /// <summary>
    /// Header the F5 AI gateway carries the key in instead of <c>Authorization</c>. Both are removed
    /// before either is set, so switching provider never leaves the other one attached.
    /// </summary>
    public const string F5AuthenticationTokenHeaderName = "X-Auth-Token";

    /// <summary>
    /// Tells an nginx-class reverse proxy not to buffer the response. Without it a proxy holds a
    /// streamed dialog turn until it completes, which turns incremental audio into one late blob.
    /// </summary>
    public const string AccelBufferingHeaderName = "X-Accel-Buffering";

    /// <summary>Value of <see cref="AccelBufferingHeaderName"/> that disables buffering.</summary>
    public const string AccelBufferingDisabled = "no";

    /// <summary><c>Cache-Control</c> value on every streamed response.</summary>
    public const string NoCacheDirective = "no-cache";
}
