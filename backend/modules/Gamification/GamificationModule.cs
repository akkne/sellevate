using Hangfire;
using Hangfire.PostgreSql;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Gamification.DependencyInjection;
using Sellevate.Gamification.Features.Achievements;
using Sellevate.Gamification.Features.League;

namespace Sellevate.Gamification;

public static class GamificationModule
{
    public static IServiceCollection AddGamificationModule(
        this IServiceCollection services,
        IConfiguration configuration,
        bool runWorkers)
    {
        services.AddGamificationDataAccess(configuration);
        services.AddGamificationServices(configuration);
        services.AddHostedService<DialogWeightsInitializer>();

        if (runWorkers)
        {
            services.AddHangfire(options => options.UsePostgreSqlStorage(
                storage => storage.UseNpgsqlConnection(PostgresConnectionStrings.Workload(configuration, system: true)),
                new PostgreSqlStorageOptions { SchemaName = "hangfire" }));
            services.AddHostedService<GamificationRecurringJobRegistrar>();
            services.AddHangfireServer(options => options.WorkerCount = 2);
        }

        return services;
    }

    /// <summary>Seeds global catalogues only on an explicit clean installation.</summary>
    public static async Task InitializeGamificationAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<TenantContext>().EnterSystemMode();
        await services.GetRequiredService<AchievementSeeder>().SeedAsync(app.Lifetime.ApplicationStopping);
        await services.GetRequiredService<LeagueSettingsSeeder>().SeedAsync(app.Lifetime.ApplicationStopping);
    }
}
