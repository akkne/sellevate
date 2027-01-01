using Microsoft.Extensions.Http.Resilience;
using Sellevate.Ai.Common.Constants;
using Sellevate.Ai.Infrastructure.Configuration;

namespace Sellevate.Ai.Infrastructure.Http;

/// <summary>Registers isolated named clients for text, speech, and the private Codex worker.</summary>
public static class UpstreamHttpClientServiceCollectionExtensions
{
    /// <summary>
    /// The standalone preview also registers transcription, without the host's provider policies.
    /// Keep its 35-second timeout. The full host applies its configured timeouts and retry policy.
    /// </summary>
    internal static void AddWhisperHttpClient(this IServiceCollection services)
    {
        services.AddHttpClient(AiProviderHttpConstants.WhisperClientName, client => client.Timeout = TimeSpan.FromSeconds(35))
            .UseSocketsHttpHandler((handler, _) =>
            {
                handler.AllowAutoRedirect = false;
                handler.UseCookies = false;
            });
    }

    public static IServiceCollection AddUpstreamHttpClients(
        this IServiceCollection services,
        IConfiguration configuration,
        bool runWorkers)
    {
        services.Configure<UpstreamResilienceConfiguration>(
            configuration.GetSection(UpstreamResilienceConfiguration.SectionName));
        services.Configure<UpstreamWarmupConfiguration>(
            configuration.GetSection(UpstreamWarmupConfiguration.SectionName));

        var resilience = configuration
            .GetSection(UpstreamResilienceConfiguration.SectionName)
            .Get<UpstreamResilienceConfiguration>() ?? new UpstreamResilienceConfiguration();

        string[] upstreamClientNames =
        [
            AiProviderHttpConstants.OpenAiClientName,
            AiProviderHttpConstants.WhisperClientName,
            AiProviderHttpConstants.YandexTtsClientName,
            AiProviderHttpConstants.FishAudioClientName,
        ];

        foreach (var upstreamClientName in upstreamClientNames)
        {
            services.AddHttpClient(upstreamClientName)
                .UseSocketsHttpHandler((handler, _) =>
                {
                    handler.PooledConnectionIdleTimeout = TimeSpan.FromMinutes(resilience.PooledConnectionIdleTimeoutMinutes);
                    handler.PooledConnectionLifetime = TimeSpan.FromMinutes(resilience.PooledConnectionLifetimeMinutes);
                })
                .ConfigureHttpClient(client =>
                    client.Timeout = TimeSpan.FromSeconds(resilience.HandlerTimeoutSeconds))
                .SetHandlerLifetime(TimeSpan.FromMinutes(resilience.HandlerLifetimeMinutes))
                .AddStandardResilienceHandler(options =>
                {
                    options.AttemptTimeout.Timeout =
                        TimeSpan.FromSeconds(resilience.AttemptTimeoutSeconds);
                    options.Retry.MaxRetryAttempts = resilience.MaximumRetryAttempts;
                    options.Retry.Delay = TimeSpan.FromSeconds(resilience.RetryDelaySeconds);
                    options.CircuitBreaker.SamplingDuration =
                        TimeSpan.FromSeconds(resilience.CircuitBreakerSamplingSeconds);
                    options.CircuitBreaker.MinimumThroughput = resilience.CircuitBreakerMinimumThroughput;
                    options.TotalRequestTimeout.Timeout =
                        TimeSpan.FromSeconds(resilience.TotalRequestTimeoutSeconds);
                });
        }

        services.AddHttpClient(PromptProviderClient.CodexClientName, client =>
        {
            client.BaseAddress = new Uri(configuration["CodexService:BaseUrl"] ?? "http://codex:8080/");
            client.Timeout = TimeSpan.FromSeconds(configuration.GetValue("CodexService:TimeoutSeconds", 180) + 5);
            var secret = configuration["InternalAuth:ServiceSecret"];
            if (!string.IsNullOrWhiteSpace(secret))
            {
                client.DefaultRequestHeaders.Add("X-Internal-Service-Secret", secret);
            }
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddHttpClient();
        services.AddSingleton<UpstreamConnectionWarmup>();
        if (runWorkers)
        {
            services.AddHostedService<UpstreamConnectionWarmupService>();
        }

        return services;
    }
}
