using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.Identity.Features.Organizations.Services.Implementation;

namespace Sellevate.Identity.Features.Organizations;

public static class OrganizationBootstrapServiceCollectionExtensions
{
    public static IServiceCollection AddOrganizationBootstrapFeatureServices(this IServiceCollection services)
    {
        services.AddScoped<IIdentityBootstrap, OrganizationBootstrapService>();
        return services;
    }
}
