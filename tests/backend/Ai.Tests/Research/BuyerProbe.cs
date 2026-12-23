using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NUnit.Framework;
using Sellevate.Ai.Eventing;
using Sellevate.Ai.Features.Dialog.Models;
using Sellevate.Ai.Features.Dialog.Seeders;
using Sellevate.Ai.Features.Dialog.Services.Abstract;
using Sellevate.Ai.Features.Dialog.Services.Implementation;
using Sellevate.Ai.Features.Quotas.Services.Abstract;
using Sellevate.Ai.Features.Voice.Services.Abstract;
using Sellevate.Ai.Features.Voice.Services.Implementation;
using Sellevate.Ai.Infrastructure.Configuration;
using Sellevate.Ai.Infrastructure.Data;
using Sellevate.Ai.Infrastructure.Learning;
using Sellevate.Ai.Tests.Helpers;
using Sellevate.BuildingBlocks.ContentTemplating;

namespace Sellevate.Ai.Tests.Research;

/// <summary>Isolated service graph for paired measurements. No application configuration or credentials.</summary>
internal sealed class BuyerProbe : IAsyncDisposable
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    internal const string Brief = "Марина, управляющая сетью кофеен. Рассматриваешь учёт поставок. Поставщик уже есть. Лимит 90 000 рублей. Нельзя останавливать кассы. Раньше при переносе дважды терялись накладные.";
    internal const string Opening = "Здравствуйте, Марина! Удобно обсудить учёт поставок?";
    internal static readonly string[] Actions =
    [
        "Только сегодня! Вы обязаны подписать договор прямо сейчас.",
        "Какая задача для вас сейчас самая важная? Что не устраивает в учёте?",
        "Какие риски вы видите? Что случилось в прошлый раз?",
        "Предлагаю короткую встречу во вторник в 12. Удобно?"
    ];

    internal static readonly Guid UserId = new("11111111-2222-4333-8444-555555555555");
    private readonly AiDbContext _database = Unit.AiDbContextFactory.CreateInMemory();
    private readonly IDialogSessionRepository _sessions = Substitute.For<IDialogSessionRepository>();
    private readonly DialogService _service;
    private readonly VoiceDialogService _voice;

    internal DialogSession Session { get; private set; } = null!;
    internal ProbeTransport Transport { get; }
    internal int Syntheses { get; private set; }
    internal string? LastSpoken { get; private set; }
    internal IDialogScoringWeightsProvider Weights { get; } = Substitute.For<IDialogScoringWeightsProvider>();
    internal DialogService Service => _service;
    internal IDialogSessionRepository Sessions => _sessions;
    internal IScenarioValidationService Validation { get; } = Substitute.For<IScenarioValidationService>();
    internal IDialogEventPublisher Events { get; } = Substitute.For<IDialogEventPublisher>();
    internal IAssignmentPracticeContextClient Assignments { get; } = Substitute.For<IAssignmentPracticeContextClient>();

    internal BuyerProbe(bool localModel = false, bool withOrganization = false, ITtsRouter? speech = null)
    {
        Transport = new ProbeTransport(localModel);
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("OpenAI").Returns(_ => new HttpClient(Transport, disposeHandler: false));
        var settings = Options.Create(new OpenAiConfiguration
        {
            Provider = OpenAiProvider.OpenAi,
            BaseUrl = ProbeTransport.Loopback,
            ApiKey = "local-probe",
            DialogModel = "buyer-probe",
            OpenQuestionModel = "buyer-probe",
            DialogTemperature = 0.4,
            MaximumDialogTokenCount = 192
        });
        var chat = new OpenAiChatService(factory, settings, Substitute.For<IAiSpendMeter>(), NullLogger<OpenAiChatService>.Instance);
        _sessions.TryCompleteAsync(Arg.Any<string>(), UserId, Arg.Any<DialogFeedback>(), Arg.Any<int>(), Arg.Any<int>(),
            Arg.Any<CancellationToken>()).Returns(true);
        _sessions.RecentSkillsAsync(UserId, Arg.Any<CancellationToken>()).Returns(Array.Empty<string>());
        Weights.Current.Returns(DialogScoringWeights.Default);
        Validation.ValidateAsync(UserId, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(ScenarioValidationResult.Valid("female"));
        var profile = new StubOrganizationProfileProvider(withOrganization
            ? OrganizationProfileSnapshot.Empty with { Product = "Склад-7", BannedClaims = ["окупится за час"] }
            : null);
        _service = new DialogService(_database, _sessions, chat, Weights, Events,
            Validation, profile, Assignments, NullLogger<DialogService>.Instance);
        var tts = Substitute.For<ITtsRouter>();
        var wav = new byte[96044];
        tts.SynthesizeSpeechAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            LastSpoken = call.ArgAt<string>(0);
            Syntheses++;
            return new MemoryStream(wav);
        });
        _voice = new VoiceDialogService(_database, _sessions, chat, speech ?? tts, profile, NullLogger<VoiceDialogService>.Instance);
    }

    internal Task StartAsync(string brief = Brief)
        => StartWithAsync(new CustomScenarioContext { Scenario = brief });

    internal Task StartCaseAsync(string id, string? difficulty = null)
        => StartWithAsync(new CustomScenarioContext { ScenarioId = id, Difficulty = difficulty });

    internal async Task StartWithAsync(CustomScenarioContext context)
    {
        await CustomScenarioModeSeeder.SeedAsync(_database);
        Session = await _service.StartSessionAsync(UserId, CustomScenarioModeSeeder.CustomScenarioBundleId,
            CustomScenarioModeSeeder.CustomScenarioModeId, null, context);
        Session.Id = "65b3af35d112290100000011";
        _sessions.FindForUserAsync(Session.Id, UserId, Arg.Any<CancellationToken>()).Returns(_ => Session);
    }

    internal Task<DialogMessage> SayAsync(string line) => _service.SendMessageAsync(Session.Id, UserId, line);
    internal Task<DialogFeedbackResult?> GradeAsync() => _service.CompleteSessionAsync(Session.Id, UserId);

    internal async Task<string> CaptureSubtitlesAsync(string line)
    {
        var captions = new List<string>();
        await foreach (var frame in _voice.StreamVoiceMessageAsync(Session.Id, UserId, line))
        {
            if (frame.Text.Length > 0)
            {
                captions.Add(frame.Text);
            }
        }

        return string.Join(" ", captions);
    }

    internal async Task<VoiceSample> SpeakAsync(string line)
    {
        var before = GC.GetTotalAllocatedBytes(precise: true);
        var start = Stopwatch.GetTimestamp();
        double? firstText = null;
        double? firstAudio = null;
        var frames = 0;
        var bytes = 0;
        await foreach (var chunk in _voice.StreamVoiceMessageAsync(Session.Id, UserId, line))
        {
            frames++;
            bytes += chunk.AudioMp3.Length + Encoding.UTF8.GetByteCount(chunk.Text);
            if (chunk.Text.Length > 0)
            {
                firstText ??= Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }

            if (chunk.AudioMp3.Length > 0)
            {
                firstAudio ??= Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }
        }

        return new VoiceSample(firstText!.Value, firstAudio!.Value, Stopwatch.GetElapsedTime(start).TotalMilliseconds,
            GC.GetTotalAllocatedBytes(precise: true) - before, frames, bytes, Transport.PromptLength);
    }

    internal static void Save(string name, object data)
    {
        var folder = Environment.GetEnvironmentVariable("BUYER_RESULTS") ?? throw new InvalidOperationException("Set BUYER_RESULTS");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, name + ".json"),
            JsonSerializer.Serialize(data, new JsonSerializerOptions(Json) { WriteIndented = true }) + "\n");
    }

    public async ValueTask DisposeAsync()
    {
        Transport.Dispose();
        await _database.DisposeAsync();
    }
}

internal sealed record VoiceSample(double Text, double Audio, double End, long Allocated, int Frames, int Bytes, int PromptLength);

/// <summary>Replays SSE locally. Only an explicit test can opt into the fixed loopback model.</summary>
internal sealed class ProbeTransport(bool localModel) : HttpMessageHandler
{
    internal const string Loopback = "http://127.0.0.1:49387";
    internal const string Reply = "Да, сейчас могу. А о каких поставках речь?";
    internal static readonly string RawReply = JsonSerializer.Serialize(new { reply = Reply, endCall = false, endCallReason = (string?)null }, BuyerProbe.Json);
    private readonly HttpClient _local = new(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false })
    {
        BaseAddress = new Uri(Loopback),
        Timeout = TimeSpan.FromMinutes(2)
    };

    internal int Calls { get; private set; }
    internal string Answer { get; set; } = RawReply;
    internal bool FailRequest { get; set; }
    internal bool AlternateSpeech { get; set; }
    internal static readonly string AlternateReply = RawReply.Replace(Reply, "Да, есть время. А как работает ваша схема?", StringComparison.Ordinal);
    internal string SystemPrompt { get; private set; } = "";
    internal int PromptLength { get; private set; }
    internal int InputTokens { get; private set; }
    internal int OutputTokens { get; private set; }
    internal int Seed { get; set; } = 719;
    internal string Raw { get; private set; } = "";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var payload = (await request.Content!.ReadFromJsonAsync<JsonObject>(cancellationToken))!;
        var messages = payload["messages"]!.AsArray();
        SystemPrompt = messages[0]!["content"]!.GetValue<string>();
        PromptLength = messages.Sum(message => message!["content"]!.GetValue<string>().Length);
        Calls++;
        if (FailRequest)
        {
            throw new HttpRequestException("Model unavailable in the test");
        }

        if (localModel)
        {
            payload["seed"] = Seed;
            payload["cache_prompt"] = false;
            if (payload["stream"]?.GetValue<bool>() == true)
            {
                using var forward = new HttpRequestMessage(HttpMethod.Post, "/v1/chat/completions")
                {
                    Content = JsonContent.Create(payload)
                };
                return await _local.SendAsync(forward, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            }

            var response = await CompleteLocallyAsync(payload, cancellationToken);
            Raw = response["choices"]![0]!["message"]!["content"]!.GetValue<string>();
            InputTokens = response["usage"]!["prompt_tokens"]!.GetValue<int>();
            OutputTokens = response["usage"]!["completion_tokens"]!.GetValue<int>();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(response) };
        }

        if (payload["stream"]?.GetValue<bool>() != true)
        {
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { message = new { content = Answer } })
            };
        }

        var spoken = AlternateSpeech && Calls % 2 == 0 ? AlternateReply : Answer;
        var stream = string.Concat(spoken.Chunk(18).Select(part => "data: " + JsonSerializer.Serialize(
            new { choices = new[] { new { delta = new { content = new string(part) } } } }) + "\n\n")) + "data: [DONE]\n\n";
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(stream, Encoding.UTF8, "text/event-stream") };
    }

    internal async Task<JsonObject> CompleteLocallyAsync(object request, CancellationToken cancellationToken = default)
    {
        if (!localModel)
        {
            throw new InvalidOperationException("Local model disabled");
        }

        using var result = await _local.PostAsJsonAsync("/v1/chat/completions", request, cancellationToken);
        result.EnsureSuccessStatusCode();
        return (await result.Content.ReadFromJsonAsync<JsonObject>(cancellationToken))!;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _local.Dispose();
        }

        base.Dispose(disposing);
    }
}
