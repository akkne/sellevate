using Sellevate.Ai.Eventing;
using Sellevate.Ai.Features.Companies;
using Sellevate.Ai.Features.ContentAdaptation;
using Sellevate.Ai.Features.ContentGeneration;
using Sellevate.Ai.Features.Dialog;
using Sellevate.Ai.Features.Dialog.Seeders;
using Sellevate.Ai.Features.Dialog.Services.Implementation;
using Sellevate.Ai.Features.Evaluation;
using Sellevate.Ai.Features.Quotas;
using Sellevate.Ai.Features.Transcription;
using Sellevate.Ai.Features.Voice;
using Sellevate.Ai.Infrastructure.Data;
using Sellevate.Ai.Infrastructure.Http;
using Sellevate.BuildingBlocks.Contracts.Ai;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Ai;

public static class AiModule
{
    public static IServiceCollection AddAiModule(this IServiceCollection services, IConfiguration configuration, bool runWorkers)
    {
        services.AddAiDataAccess(configuration);

        services.AddScoped<IDialogEventPublisher, DialogEventPublisher>();
        services.AddSingleton<IDialogScoringWeightsProvider, DialogScoringWeightsProvider>();
        services.AddSingleton<LocalEventHandler, GamificationDialogWeightsHandler>();
        services.AddSingleton<LocalEventHandler, UserReplicaHandler>();
        services.AddSingleton<LocalEventHandler, OrganizationProfileHandler>();

        services.AddDialogFeatureServices(configuration)
            .AddTranscriptionFeatureServices(configuration)
            .AddVoiceFeatureServices(configuration)
            .AddEvaluationFeatureServices()
            .AddCompanyAiFeatureServices()
            .AddContentGenerationFeatureServices()
            .AddContentAdaptationFeatureServices()
            .AddQuotaFeatureServices(configuration)
            .AddUpstreamHttpClients(configuration, runWorkers);

        if (runWorkers)
        {
            services.AddHostedService<DialogEvaluationRecovery>();
        }

        services.AddScoped<AiOperation>();
        services.AddScoped<ICompanyAi, CompanyAi>();
        services.AddScoped<ILearningAi, LearningAi>();
        return services;
    }

    public static async Task InitializeAiAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().EnterSystemMode();
        var database = scope.ServiceProvider.GetRequiredService<AiDbContext>();
        await CompanyCallModeSeeder.SeedAsync(database);
        await CustomScenarioModeSeeder.SeedAsync(database);
    }
}
