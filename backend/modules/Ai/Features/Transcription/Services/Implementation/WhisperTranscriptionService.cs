using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Sellevate.Ai.Common.Constants;
using Sellevate.Ai.Features.Quotas.Models;
using Sellevate.Ai.Features.Quotas.Services.Abstract;
using Sellevate.Ai.Features.Transcription.Constants;
using Sellevate.Ai.Features.Transcription.Models;
using Sellevate.Ai.Features.Transcription.Services.Abstract;
using Sellevate.Ai.Infrastructure.Configuration;

namespace Sellevate.Ai.Features.Transcription.Services.Implementation;

/// <summary>
/// Transcribes audio at the configured Whisper endpoint with an optional, request-scoped credential.
/// A self-hosted endpoint receives no provider credential. A failed transcription leaves the user's
/// draft editable so they can type or record again.
///
/// <para>
/// <b>Usage is recorded and deliberately not gated</b> (Phase 40.33). Whisper bills per second of
/// audio and this service never learns the duration — it forwards a file it does not decode — so the
/// only honest unit here is transcribed characters. That is a good enough proxy to see a spike on the
/// spend report and not good enough to refuse a call on. Recorded in <c>docs/roadmap.md</c>.
/// </para>
///
/// <para>
/// A provider rejection is logged as a warning and only a 5xx as an error, so a bad upload does not
/// read as a defect here. Response bodies may echo credentials and are omitted from logs.
/// </para>
/// </summary>
internal sealed class WhisperTranscriptionService(
    IHttpClientFactory httpClientFactory,
    IOptions<WhisperConfiguration> whisperOptions,
    IOptions<OpenAiConfiguration> openAiOptions,
    IAiSpendMeter spendMeter,
    ILogger<WhisperTranscriptionService> logger) : ITranscriptionService
{
    private const string FileFormFieldName = "file";
    private const string ModelFormFieldName = "model";
    private const string ResponseFormatFormFieldName = "response_format";
    private const string LanguageFormFieldName = "language";
    private const string TextPropertyName = "text";
    private const string LanguagePropertyName = "language";
    private const int LowestServerErrorStatusCode = 500;

    public async Task<TranscriptionResult> TranscribeAsync(
        Stream audioStream,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        var configuration = whisperOptions.Value;
        var apiKey = configuration.SelfHosted ? null : ResolveCloudKey(configuration);
        using var httpClient = httpClientFactory.CreateClient(AiProviderHttpConstants.WhisperClientName);
        httpClient.DefaultRequestHeaders.Clear();
        using var request = new HttpRequestMessage(HttpMethod.Post, configuration.ApiUrl);
        if (apiKey is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(AiProviderHttpConstants.BearerScheme, apiKey);
        }

        using var form = new MultipartFormDataContent();

        var fileContent = new StreamContent(audioStream);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(ResolveMimeType(fileName));
        form.Add(fileContent, FileFormFieldName, fileName);
        form.Add(new StringContent(configuration.Model), ModelFormFieldName);
        form.Add(new StringContent(configuration.ResponseFormat), ResponseFormatFormFieldName);

        if (!string.IsNullOrEmpty(configuration.Language))
        {
            form.Add(new StringContent(configuration.Language), LanguageFormFieldName);
        }

        logger.LogInformation("Sending audio file {FileName} to Whisper API (model={Model})", fileName, configuration.Model);

        request.Content = form;
        using var response = await httpClient.SendAsync(request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            if ((int)response.StatusCode >= LowestServerErrorStatusCode)
            {
                logger.LogError("Whisper API failed with {StatusCode}", (int)response.StatusCode);
            }
            else
            {
                logger.LogWarning("Whisper API rejected the request with {StatusCode}", (int)response.StatusCode);
            }

            throw new InvalidOperationException("AI provider error");
        }

        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

        JsonElement json;
        try
        {
            using var document = JsonDocument.Parse(responseBody);
            json = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            logger.LogWarning("Whisper API returned a non-JSON body");
            throw new InvalidOperationException("AI provider returned an unreadable response");
        }

        var text = json.TryGetProperty(TextPropertyName, out var textElement)
            ? textElement.GetString() ?? string.Empty
            : string.Empty;

        var detectedLanguage = json.TryGetProperty(LanguagePropertyName, out var languageElement)
            ? languageElement.GetString()
            : null;

        logger.LogInformation("Whisper transcription succeeded. Language={Language}, Length={Length}",
            detectedLanguage, text.Length);

        await spendMeter.RecordSpeechUsageAsync(
            AiUsageKinds.Stt, configuration.Model, text.Length, cancellationToken);

        return new TranscriptionResult(text, detectedLanguage);
    }

    private string ResolveCloudKey(WhisperConfiguration configuration)
    {
        var key = configuration.ApiKey?.Trim();
        if (!AiSecretPlaceholders.IsRealSecret(key))
        {
            var text = openAiOptions.Value;
            key = text.Provider is OpenAiProvider.OpenAi or OpenAiProvider.OPENAI_CODEX ? text.ApiKey?.Trim() : null;
        }

        if (key is null || !AiSecretPlaceholders.IsRealSecret(key) || key.Any(char.IsWhiteSpace) || key.Any(char.IsControl))
        {
            throw new InvalidOperationException("Speech transcription is not configured.");
        }

        return key;
    }

    private static string ResolveMimeType(string fileName)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        return TranscriptionAudioFormats.MimeTypesByExtension.TryGetValue(extension, out var mimeType)
            ? mimeType
            : TranscriptionAudioFormats.FallbackMimeType;
    }
}
