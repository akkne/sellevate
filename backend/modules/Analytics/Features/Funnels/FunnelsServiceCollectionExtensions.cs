using Sellevate.Analytics.Features.Funnels.Eventing;
using Sellevate.Analytics.Features.Funnels.Services.Abstract;
using Sellevate.Analytics.Features.Funnels.Services.Implementation;
using Sellevate.BuildingBlocks.Messaging;

namespace Sellevate.Analytics.Features.Funnels;

public static class FunnelsServiceCollectionExtensions
{
    public static IServiceCollection AddFunnelsFeatureServices(this IServiceCollection services, bool runWorkers)
    {
        services.AddSingleton<IFunnelEventRecorder, FunnelEventRecorder>();
        services.AddSingleton<LocalEventHandler, FunnelEventsHandler>();
        if (runWorkers)
        {
            services.AddHostedService<FunnelRecoveryService>();
        }

        return services;
    }
}
