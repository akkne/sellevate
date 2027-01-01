using Microsoft.EntityFrameworkCore;
using Sellevate.Ai.Infrastructure.Mongo;
using Sellevate.BuildingBlocks.DependencyInjection;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Ai.Infrastructure.Data;

internal static class AiDataAccessServiceCollectionExtensions
{
    /// <summary>
    /// Shares the scoped tenant context across query filters and interceptors.
    /// </summary>
    public static IServiceCollection AddAiDataAccess(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<AiDbContext>((serviceProvider, databaseOptions) =>
            databaseOptions
                .UseModulePostgres<AiDbContext>(serviceProvider, configuration)
                .AddInterceptors(
                    serviceProvider.GetRequiredService<TenantSaveChangesInterceptor>(),
                    serviceProvider.GetRequiredService<TenantConnectionInterceptor>()));

        services.AddSingleton<MongoDbContext>();
        return services;
    }
}
