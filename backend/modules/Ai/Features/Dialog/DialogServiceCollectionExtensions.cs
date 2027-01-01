using Sellevate.Ai.Features.Dialog.Overrides;
using Sellevate.Ai.Features.Dialog.Services.Abstract;
using Sellevate.Ai.Features.Dialog.Services.Implementation;
using Sellevate.Ai.Features.Organizations;
using Sellevate.Ai.Infrastructure.Configuration;
using Sellevate.Ai.Infrastructure.Learning;

namespace Sellevate.Ai.Features.Dialog;

/// <summary>
/// Registers dialog services and the Learning lookups. Keep the session repository,
/// profile provider and assignment lookup scoped because they depend on the caller's
/// tenant. The shared skill cache partitions its entries by visibility.
/// </summary>
public static class DialogServiceCollectionExtensions
{
    public static IServiceCollection AddDialogFeatureServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<OpenAiConfiguration>().Bind(configuration.GetSection(OpenAiConfiguration.SectionName))
            .Validate(options => Enum.IsDefined(options.Provider), "Unknown OpenAI:Provider")
            .Validate(options => options.Provider != OpenAiProvider.OPENAI_CODEX || !string.IsNullOrWhiteSpace(options.CodexModel),
                "OpenAI:CodexModel is required for OPENAI_CODEX")
            .ValidateOnStart();
        services.Configure<CustomScenarioConfiguration>(configuration.GetSection(CustomScenarioConfiguration.SectionName));
        services.AddScoped<IOpenAiChatService, OpenAiChatService>();
        services.AddScoped<DialogSessionRepository>();
        services.AddScoped<IDialogSessionRepository>(provider => provider.GetRequiredService<DialogSessionRepository>());
        services.AddScoped<DialogEvaluationDelivery>();
        services.AddScoped<IDialogService, DialogService>();
        services.AddScoped<IScenarioValidationService, ScenarioValidationService>();
        services.AddScoped<IDialogModeOverrideService, DialogModeOverrideService>();

        services.AddScoped<IOrganizationProfileProvider, OrganizationProfileProvider>();
        services.AddLearningLookups(configuration);

        return services;
    }
}
