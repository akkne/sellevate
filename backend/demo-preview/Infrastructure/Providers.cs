using System.Net;
using System.Text.Json;
using Sellevate.Ai.Common.Constants;
using Sellevate.Ai.Features.Dialog;
using Sellevate.Ai.Features.Quotas.Services.Abstract;
using Sellevate.Ai.Features.Transcription;
using Sellevate.Ai.Features.Voice;
using Sellevate.Codex.Features.Completions;
using Sellevate.Codex.Infrastructure;

namespace Sellevate.Demo.Infrastructure;

internal static class Providers
{
    public const string Model = "gpt-6.2-astra";

    /// <summary>Builds the provider configuration from the demo's explicit allow-list.</summary>
    public static void Register(IServiceCollection services)
    {
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["OpenAI:Provider"] = "OPENAI_CODEX",
            ["OpenAI:CodexModel"] = Model,
            ["OpenAI:CodexStreamingDialogModel"] = Model,
            ["OpenAI:ApiKey"] = Environment.GetEnvironmentVariable("DEMO_TRANSCRIPTION_KEY"),
            ["Whisper:Language"] = "ru",
            ["Voice:TtsProvider"] = "fish",
            ["Voice:MaximumCacheableTextLength"] = "0",
            ["FishAudio:ApiKey"] = Environment.GetEnvironmentVariable("FISH_AUDIO_API_KEY"),
        }).Build();

        services.AddSingleton<DemoUsage>();
        services.AddScoped<Meter>();
        services.AddScoped<IAiSpendMeter>(sp => sp.GetRequiredService<Meter>());
        services.AddDialogFeatureServices(settings);
        services.AddVoiceFeatureServices(settings);
        services.AddTranscriptionFeatureServices(settings);
        services.AddHttpContextAccessor();

        services.AddOptions<CodexConfiguration>().Bind(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["ReasoningEffort"] = "Low", ["TimeoutSeconds"] = "75" }).Build());
        services.AddSingleton<CodexCompletionService>();
        services.AddHttpClient("Codex", client =>
        {
            client.BaseAddress = new Uri("http://in-process.invalid/");
            client.Timeout = TimeSpan.FromSeconds(80);
        }).ConfigurePrimaryHttpMessageHandler(sp => new InProcessCodex(
            sp.GetRequiredService<CodexCompletionService>(), sp.GetRequiredService<IHttpContextAccessor>()));

        foreach (var name in new[] { AiProviderHttpConstants.FishAudioClientName, AiProviderHttpConstants.OpenAiClientName })
        {
            services.AddHttpClient(name, client => client.Timeout = TimeSpan.FromSeconds(35))
                .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
        }
    }
}

/// <summary>Routes metered requests from the AI module directly to the Codex worker in this process.</summary>
internal sealed class InProcessCodex(CodexCompletionService worker, IHttpContextAccessor current) : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        var input = await request.Content!.ReadFromJsonAsync<CompletionRequest>(token);
        if (input is null || input.Model != Providers.Model || input.Messages[0].Role != "system" ||
            request.RequestUri?.AbsolutePath != "/internal/completions")
        {
            throw new InvalidOperationException();
        }
        if (current.HttpContext?.GetEndpoint()?.Metadata.GetMetadata<OutputShape>() is { } shape)
        {
            input = input with { ResponseFormat = new CompletionFormat(new NamedSchema(shape.Schema)) };
        }

        var result = await worker.CompleteAsync(input, token);
        return result == null
            ? new HttpResponseMessage(HttpStatusCode.BadGateway)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(result) };
    }
}

internal sealed record OutputShape(JsonElement Schema)
{
    internal static OutputShape Of(string schema) => new(JsonSerializer.Deserialize<JsonElement>(schema));
}
