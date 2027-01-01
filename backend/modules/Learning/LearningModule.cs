using Sellevate.BuildingBlocks.Contracts.Learning;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Learning.Eventing;
using Sellevate.Learning.Features.Assignments;
using Sellevate.Learning.Features.Content;
using Sellevate.Learning.Features.ContentAdaptation;
using Sellevate.Learning.Features.ContentGeneration;
using Sellevate.Learning.Features.DialogReviews;
using Sellevate.Learning.Features.Exercises;
using Sellevate.Learning.Features.Lessons;
using Sellevate.Learning.Features.Lessons.Services.Abstract;
using Sellevate.Learning.Features.Programs;
using Sellevate.Learning.Features.Reference;
using Sellevate.Learning.Features.SkillTree;
using Sellevate.Learning.Features.TeamInsights;
using Sellevate.Learning.Features.Techniques;
using Sellevate.Learning.Infrastructure.Data;

namespace Sellevate.Learning;

public static class LearningModule
{
    public static IServiceCollection AddLearningModule(
        this IServiceCollection services,
        IConfiguration configuration,
        bool runWorkers)
    {
        services.AddLearningDataAccess(configuration);
        services.AddScoped<ILearningQueries, LearningQueries>();
        services.AddScoped<ILearningEventPublisher, LearningEventPublisher>();
        services.AddSingleton<LocalEventHandler, UserReplicaHandler>();
        services.AddSingleton<LocalEventHandler, OrganizationProfileHandler>();
        services.AddSingleton<LocalEventHandler, AssignmentThresholdHandler>();

        services.AddContentOverrideServices();
        services.AddContentGenerationFeatureServices(configuration);
        services.AddContentAdaptationFeatureServices(configuration);
        services.AddSkillTreeFeatureServices();
        services.AddLessonFeatureServices();
        services.AddProgramFeatureServices();
        services.AddAssignmentFeatureServices(configuration);
        services.AddTeamInsightsFeatureServices();
        services.AddDialogReviewFeatureServices();
        services.AddExerciseFeatureServices();
        services.AddExerciseDialogServices(configuration);
        services.AddReferenceFeatureServices();
        services.AddTechniqueFeatureServices();

        if (runWorkers)
        {
            services.AddHostedService<AssignmentDeadlineSweepService>();
            services.AddHostedService<AssignmentRepeatSweepService>();
            services.AddHostedService<ContentGenerationSweepService>();
            services.AddHostedService<ContentAdaptationSweepService>();
        }

        return services;
    }

    /// <summary>Only a new installation needs initial versions of the seeded lessons.</summary>
    public static async Task InitializeLearningAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().EnterSystemMode();
        var backfill = scope.ServiceProvider.GetRequiredService<ILessonVersionBackfill>();
        await backfill.BackfillMissingInitialVersionsAsync(app.Lifetime.ApplicationStopping);
    }
}
