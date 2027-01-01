using Sellevate.BuildingBlocks.Contracts.Gamification;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.Gamification.Eventing;
using Sellevate.Gamification.Features.Achievements;
using Sellevate.Gamification.Features.Achievements.Services.Abstract;
using Sellevate.Gamification.Features.Achievements.Services.Implementation;
using Sellevate.Gamification.Features.Gamification;
using Sellevate.Gamification.Features.Gamification.Services.Abstract;
using Sellevate.Gamification.Features.Gamification.Services.Implementation;
using Sellevate.Gamification.Features.League;
using Sellevate.Gamification.Features.League.Services.Abstract;
using Sellevate.Gamification.Features.League.Services.Implementation;
using Sellevate.Gamification.Infrastructure.Configuration;

namespace Sellevate.Gamification.DependencyInjection;

internal static class GamificationServiceCollectionExtensions
{
    internal static IServiceCollection AddGamificationServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.Configure<StreakConfiguration>(
            configuration.GetSection(StreakConfiguration.SectionName));
        services.Configure<RecurringJobConfiguration>(
            configuration.GetSection(RecurringJobConfiguration.SectionName));

        services.AddSingleton<IStreakClock, StreakClock>();

        services.AddScoped<IGamificationEventPublisher, GamificationEventPublisher>();
        services.AddScoped<ActivityRecorder>();
        services.AddScoped<IGamificationRecovery, GamificationRecovery>();

        services.AddScoped<IGamificationSettingsService, GamificationSettingsService>();
        services.AddScoped<IExperiencePointsGrantService, ExperiencePointsGrantService>();
        services.AddScoped<IStreakService, StreakService>();
        services.AddScoped<IGamificationProgressService, GamificationProgressService>();
        services.AddScoped<IGamificationEventHandler, GamificationEventHandler>();

        services.AddScoped<IAchievementService, AchievementService>();
        services.AddScoped<ILearningProgressService, LearningProgressService>();
        services.AddScoped<AchievementSeeder>();

        services.AddScoped<ILeagueService, LeagueService>();
        services.AddScoped<LeagueSettingsSeeder>();

        services.AddScoped<StreakResetJob>();
        services.AddScoped<WeeklyLeagueClosureJob>();

        services.AddSingleton<LocalEventHandler, UserReplicaHandler>();
        services.AddSingleton<LocalEventHandler, CompletedActivityHandler>();

        return services;
    }
}
