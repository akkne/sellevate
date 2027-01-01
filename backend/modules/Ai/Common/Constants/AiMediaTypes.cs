namespace Sellevate.Ai.Common.Constants;

/// <summary>
/// Media types for the browser's voice frames and AI provider responses.
/// </summary>
public static class AiMediaTypes
{
    public const string Json = "application/json";

    /// <summary>Length-prefixed text/audio frames, read by the browser voice client.</summary>
    public const string OctetStream = "application/octet-stream";

    /// <summary>Legacy JSON-lines format. Learning now reads the in-process chat stream.</summary>
    public const string NewlineDelimitedJson = "application/x-ndjson";

    /// <summary>What a provider answers with when it honoured <c>stream: true</c>.</summary>
    public const string ServerSentEvents = "text/event-stream";

    public const string WavAudio = "audio/wav";
}
