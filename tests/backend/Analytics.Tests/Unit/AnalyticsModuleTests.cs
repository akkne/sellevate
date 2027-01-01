using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NUnit.Framework;
using Sellevate.Analytics.Features.Funnels.Eventing;
using Sellevate.Analytics.Features.Presence.Services.Implementation;
using Sellevate.BuildingBlocks.Messaging;

namespace Sellevate.Analytics.Tests.Unit;

[TestFixture]
public sealed class AnalyticsModuleTests
{
    [TestCase(true)]
    [TestCase(false)]
    public void Registration_AlwaysHandlesEvents_AndOnlySchedulesWorkersWhenEnabled(bool runWorkers)
    {
        var services = new ServiceCollection()
            .AddAnalyticsModule(new ConfigurationBuilder().Build(), runWorkers);
        services.Single(service => service.ServiceType == typeof(LocalEventHandler))
            .ImplementationType.Should().Be(typeof(FunnelEventsHandler));

        var workers = services.Where(service => service.ServiceType == typeof(IHostedService))
            .Select(service => service.ImplementationType);
        if (runWorkers)
        {
            workers.Should().BeEquivalentTo([typeof(PresenceGaugeUpdaterService), typeof(FunnelRecoveryService)]);
        }
        else
        {
            workers.Should().BeEmpty();
        }
    }
}
