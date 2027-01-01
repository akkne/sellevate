using Sellevate.Analytics.Features.Funnels;
using Sellevate.Analytics.Features.Presence;
using Sellevate.Analytics.Features.Tracking;

namespace Sellevate.Analytics;

public static class AnalyticsModule
{
    public static IServiceCollection AddAnalyticsModule(
        this IServiceCollection services, IConfiguration configuration, bool runWorkers)
        => services.AddTrackingFeatureServices()
            .AddPresenceFeatureServices(configuration, runWorkers)
            .AddFunnelsFeatureServices(runWorkers);
}
