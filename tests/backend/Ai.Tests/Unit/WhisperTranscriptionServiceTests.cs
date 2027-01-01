using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NUnit.Framework;
using Sellevate.Ai.Common.Constants;
using Sellevate.Ai.Features.Quotas.Models;
using Sellevate.Ai.Features.Quotas.Services.Abstract;
using Sellevate.Ai.Features.Transcription;
using Sellevate.Ai.Features.Transcription.Services.Implementation;
using Sellevate.Ai.Infrastructure.Configuration;
using Sellevate.Ai.Tests.Helpers;

namespace Sellevate.Ai.Tests.Unit;

[TestFixture]
internal sealed class WhisperTranscriptionServiceTests
{
    private const string TextKey = "fixture-text-key";
    private const string SpeechKey = "fixture-whisper-key";
    private const string CustomEndpoint = "https://whisper.example.test/compat/audio/transcriptions?version=1";

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public string? Url { get; private set; }
        public string? Authorization { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            request.Method.Should().Be(HttpMethod.Post);
            Url = request.RequestUri!.AbsoluteUri;
            Authorization = request.Headers.Authorization?.ToString();
            request.Headers.Contains("X-Auth-Token").Should().BeFalse();
            request.Headers.Contains("X-Internal-Service-Secret").Should().BeFalse();
            request.Headers.Contains("X-Api-Key").Should().BeFalse();
            request.Headers.Contains("Cookie").Should().BeFalse();
            request.Headers.Contains("Proxy-Authorization").Should().BeFalse();
            request.Content.Should().BeOfType<MultipartFormDataContent>();
            Body = await request.Content!.ReadAsStringAsync(token);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { text = "Слова", language = "ru" }),
            };
        }
    }

    private static WhisperTranscriptionService Create(
        WhisperConfiguration whisper, OpenAiConfiguration text, IHttpClientFactory factory, IAiSpendMeter meter)
        => new(factory, Options.Create(whisper), Options.Create(text), meter, NullLogger<WhisperTranscriptionService>.Instance);

    private static IHttpClientFactory ContaminatedFactory(RecordingHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(AiProviderHttpConstants.WhisperClientName).Returns(_ =>
        {
            var client = new HttpClient(handler, disposeHandler: false);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "inherited");
            client.DefaultRequestHeaders.ProxyAuthorization = new AuthenticationHeaderValue("Basic", "inherited");
            client.DefaultRequestHeaders.Add("X-Auth-Token", TextKey);
            client.DefaultRequestHeaders.Add("X-Internal-Service-Secret", "worker-only");
            client.DefaultRequestHeaders.Add("X-Api-Key", "inherited");
            client.DefaultRequestHeaders.Add("Cookie", "session=inherited");
            return client;
        });
        return factory;
    }

    [TestCase(OpenAiProvider.F5Ai)]
    [TestCase(OpenAiProvider.OpenAi)]
    [TestCase(OpenAiProvider.OPENAI_CODEX)]
    public async Task Explicit_key_is_used_only_as_the_transcription_bearer(OpenAiProvider provider)
    {
        using var handler = new RecordingHandler();
        var factory = ContaminatedFactory(handler);
        var meter = Substitute.For<IAiSpendMeter>();
        var service = Create(new WhisperConfiguration { ApiKey = SpeechKey, ApiUrl = CustomEndpoint, Language = "ru" },
            new OpenAiConfiguration { Provider = provider, ApiKey = TextKey }, factory, meter);
        using var audio = new MemoryStream("audio fixture"u8.ToArray());

        var result = await service.TranscribeAsync(audio, "input.wav");

        result.Text.Should().Be("Слова");
        result.Language.Should().Be("ru");
        handler.Calls.Should().Be(1);
        handler.Url.Should().Be(CustomEndpoint);
        handler.Authorization.Should().Be($"Bearer {SpeechKey}");
        handler.Body.Should().Contain("audio fixture").And.Contain("whisper-1").And.Contain("verbose_json")
            .And.NotContain(TextKey).And.NotContain(SpeechKey);
        factory.DidNotReceive().CreateClient(AiProviderHttpConstants.OpenAiClientName);
        await meter.Received(1).RecordSpeechUsageAsync(AiUsageKinds.Stt, "whisper-1", result.Text.Length);
    }

    [TestCase(OpenAiProvider.OpenAi)]
    [TestCase(OpenAiProvider.OPENAI_CODEX)]
    public async Task Existing_OpenAI_installations_keep_the_default_URL_and_key(OpenAiProvider provider)
    {
        using var handler = new RecordingHandler();
        var service = Create(new WhisperConfiguration(), new OpenAiConfiguration { Provider = provider, ApiKey = TextKey },
            ContaminatedFactory(handler), Substitute.For<IAiSpendMeter>());
        using var audio = new MemoryStream([1, 2, 3]);

        await service.TranscribeAsync(audio, "voice.webm");

        handler.Url.Should().Be("https://api.openai.com/v1/audio/transcriptions");
        handler.Authorization.Should().Be($"Bearer {TextKey}");
        handler.Body.Should().NotContain(TextKey);
    }

    [TestCase(OpenAiProvider.F5Ai, null, TextKey)]
    [TestCase(OpenAiProvider.F5Ai, " ", TextKey)]
    [TestCase(OpenAiProvider.F5Ai, " INJECTED_FROM_ENV ", TextKey)]
    [TestCase(OpenAiProvider.F5Ai, "replace_with_whisper_key", TextKey)]
    [TestCase(OpenAiProvider.F5Ai, "invalid\r\nkey", TextKey)]
    [TestCase(OpenAiProvider.OpenAi, "", "REPLACE_WITH_OPENAI_KEY")]
    [TestCase(OpenAiProvider.OPENAI_CODEX, null, "INJECTED_FROM_ENV")]
    public async Task Missing_credentials_fail_before_opening_a_client_or_reading_the_audio(
        OpenAiProvider provider, string? speechKey, string textKey)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        var meter = Substitute.For<IAiSpendMeter>();
        var service = Create(new WhisperConfiguration { ApiKey = speechKey },
            new OpenAiConfiguration { Provider = provider, ApiKey = textKey }, factory, meter);
        using var audio = new MemoryStream([1, 2, 3]);

        var send = () => service.TranscribeAsync(audio, "input.wav");

        (await send.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().NotContain(textKey);
        audio.Position.Should().Be(0);
        factory.DidNotReceiveWithAnyArgs().CreateClient(default!);
        meter.ReceivedCalls().Should().BeEmpty();
    }

    [TestCase(OpenAiProvider.F5Ai)]
    [TestCase(OpenAiProvider.OpenAi)]
    [TestCase(OpenAiProvider.OPENAI_CODEX)]
    public async Task Self_hosted_Whisper_receives_no_credentials_even_when_both_keys_are_set(OpenAiProvider provider)
    {
        const string endpoint = "http://whisper.local.test:15011/v1/audio/transcriptions";
        using var handler = new RecordingHandler();
        var service = Create(new WhisperConfiguration { SelfHosted = true, ApiKey = SpeechKey, ApiUrl = endpoint },
            new OpenAiConfiguration { Provider = provider, ApiKey = TextKey },
            ContaminatedFactory(handler), Substitute.For<IAiSpendMeter>());
        using var audio = new MemoryStream("local audio"u8.ToArray());

        await service.TranscribeAsync(audio, "input.ogg");

        handler.Calls.Should().Be(1);
        handler.Url.Should().Be(endpoint);
        handler.Authorization.Should().BeNull();
        handler.Body.Should().Contain("local audio").And.NotContain(TextKey).And.NotContain(SpeechKey);
    }

    [Test]
    public async Task Dedicated_transport_disables_redirects_and_cookies_in_both_hosts()
    {
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Whisper:ApiKey"] = SpeechKey,
        }).Build();
        await using var preview = new ServiceCollection().AddTranscriptionFeatureServices(settings).BuildServiceProvider();
        await using var api = AiTestHost.Build();

        preview.GetRequiredService<IOptions<WhisperConfiguration>>().Value.ApiKey.Should().Be(SpeechKey);
        AssertTransport(preview, TimeSpan.FromSeconds(35));
        using var text = api.GetRequiredService<IHttpClientFactory>().CreateClient(AiProviderHttpConstants.OpenAiClientName);
        AssertTransport(api, text.Timeout, expectResilience: true);
    }

    private static void AssertTransport(IServiceProvider services, TimeSpan timeout, bool expectResilience = false)
    {
        using var client = services.GetRequiredService<IHttpClientFactory>().CreateClient(AiProviderHttpConstants.WhisperClientName);
        client.Timeout.Should().Be(timeout);
        client.DefaultRequestHeaders.Should().BeEmpty();

        var handlers = services.GetRequiredService<IHttpMessageHandlerFactory>();
        var handler = handlers.CreateHandler(AiProviderHttpConstants.WhisperClientName);
        var hasResilience = false;
        while (handler is DelegatingHandler wrapper)
        {
            hasResilience |= wrapper is ResilienceHandler;
            handler = wrapper.InnerHandler!;
        }

        hasResilience.Should().Be(expectResilience);

        var transport = handler.Should().BeOfType<SocketsHttpHandler>().Which;
        transport.AllowAutoRedirect.Should().BeFalse();
        transport.UseCookies.Should().BeFalse();
    }
}
