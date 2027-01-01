using Microsoft.EntityFrameworkCore;
using Sellevate.BuildingBlocks.DependencyInjection;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Identity.Infrastructure.Data;

/// <summary>
/// Keep both tenant interceptors on this scoped context. The invite query filter captures the
/// current tenant and must never be reused across requests through context pooling.
/// </summary>
public static class IdentityDataServiceCollectionExtensions
{
    public static IServiceCollection AddIdentityDataAccess(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddModuleDbContext<IdentityDbContext>((serviceProvider, databaseOptions) =>
            databaseOptions
                .UseModulePostgres<IdentityDbContext>(serviceProvider, configuration)
                .AddInterceptors(
                    serviceProvider.GetRequiredService<TenantSaveChangesInterceptor>(),
                    serviceProvider.GetRequiredService<TenantConnectionInterceptor>()));

        return services;
    }
}
