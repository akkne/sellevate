using Sellevate.Organization.Features.DemoRequests.Services.Abstract;
using Sellevate.Organization.Features.DemoRequests.Services.Implementation;
using Sellevate.Organization.Infrastructure;
using Sellevate.Organization.Infrastructure.Configuration;

namespace Sellevate.Organization.Features.DemoRequests;

public static class DemoRequestFeatureServiceCollectionExtensions
{
    public static IServiceCollection AddDemoRequestFeatureServices(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<DemoRequestConfiguration>(
            configuration.GetSection(DemoRequestConfiguration.SectionName));
        services.Configure<FrontendConfiguration>(
            configuration.GetSection(FrontendConfiguration.SectionName));

        services.AddScoped<IDemoRequestService, DemoRequestService>();
        services.AddSingleton<IDemoRequestProvisioningLock>(_ => new DemoRequestProvisioningLock(configuration));
        services.AddScoped<IDemoRequestProvisioningService, DemoRequestProvisioningService>();
        services.AddSingleton<IDemoRequestNotificationComposer, DemoRequestNotificationComposer>();

        return services;
    }
}
