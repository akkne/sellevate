using Sellevate.BuildingBlocks.DependencyInjection;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Gamification.Infrastructure.Data;

namespace Sellevate.Gamification.DependencyInjection;

internal static class GamificationDataAccessServiceCollectionExtensions
{
    internal static IServiceCollection AddGamificationDataAccess(
        this IServiceCollection services, IConfiguration configuration)
        => services.AddModuleDbContext<GamificationDbContext>((provider, options) =>
            options.UseModulePostgres<GamificationDbContext>(provider, configuration)
                .AddInterceptors(
                    provider.GetRequiredService<TenantSaveChangesInterceptor>(),
                    provider.GetRequiredService<TenantConnectionInterceptor>()));
}
