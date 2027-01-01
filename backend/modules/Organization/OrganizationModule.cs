using Sellevate.BuildingBlocks.DependencyInjection;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Organization.Features.DemoRequests;
using Sellevate.Organization.Features.Organizations;
using Sellevate.Organization.Features.Organizations.Services.Abstract;
using Sellevate.Organization.Infrastructure;
using Sellevate.Organization.Infrastructure.Data;

namespace Sellevate.Organization;

public static class OrganizationModule
{
    public static IServiceCollection AddOrganizationModule(
        this IServiceCollection services, IConfiguration configuration, bool runWorkers)
    {
        services.AddModuleDbContext<OrganizationDbContext>((provider, options) =>
            options.UseModulePostgres<OrganizationDbContext>(provider, configuration)
                .AddInterceptors(
                    provider.GetRequiredService<TenantSaveChangesInterceptor>(),
                    provider.GetRequiredService<TenantConnectionInterceptor>()));

        services.AddScoped<IOrganizationAccess, OrganizationAccess>();
        services.AddExceptionHandler<OrganizationExceptionHandler>();
        return services.AddOrganizationFeatureServices().AddDemoRequestFeatureServices(configuration);
    }
}
