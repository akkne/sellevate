using Amazon.S3;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NSubstitute;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.DependencyInjection;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.Identity.Contracts.Storage;
using Sellevate.Identity.Eventing;
using Sellevate.Identity.Features.Auth;
using Sellevate.Identity.Features.Membership;
using Sellevate.Identity.Infrastructure.Configuration;

namespace Sellevate.Identity.Tests.Unit;

[TestFixture]
public sealed class IdentityModuleTests
{
    [TestCase(true)]
    [TestCase(false)]
    public void Local_handlers_remain_registered_when_cleanup_workers_are_disabled(bool runWorkers)
    {
        var configuration = CreateConfiguration();
        var services = new ServiceCollection();
        services.AddSellevateTenancy().AddSellevateEventing(configuration);
        services.AddIdentityModule(configuration, runWorkers);
        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<IIdentityDirectory>().Should().BeOfType<IdentityDirectory>();
        scope.ServiceProvider.GetRequiredService<IIdentityBootstrap>().Should().NotBeNull();
        scope.ServiceProvider.GetRequiredService<IUserEventPublisher>().Should().BeOfType<UserEventPublisher>();
        provider.GetServices<LocalEventHandler>().Should().ContainSingle().Which.Should().BeOfType<OrganizationReplicaHandler>();

        var workers = services.Where(item => item.ServiceType == typeof(IHostedService))
            .Select(item => item.ImplementationType).ToArray();
        if (runWorkers)
        {
            workers.Should().BeEquivalentTo([typeof(ExpiredEmailVerificationCleanupService), typeof(ExpiredRefreshTokenCleanupService)]);
        }
        else
        {
            workers.Should().BeEmpty();
        }
    }

    [Test]
    public void Avatar_configuration_and_client_are_independent_of_other_module_buckets()
    {
        var services = new ServiceCollection();
        var existingClient = Substitute.For<IAmazonS3>();
        services.AddSingleton(existingClient);
        services.AddIdentityModule(CreateConfiguration(), runWorkers: false);
        using var provider = services.BuildServiceProvider();

        provider.GetServices<IAmazonS3>().Should().ContainSingle().Which.Should().BeSameAs(existingClient);
        var settings = provider.GetRequiredService<IOptions<S3Configuration>>().Value;
        settings.Bucket.Should().Be("avatars");
        settings.Endpoint.Should().Be("http://avatars.example.test");
        var storage = provider.GetRequiredService<IObjectStorage>();
        provider.GetRequiredService<IObjectStorage>().Should().BeSameAs(storage);
        existingClient.ReceivedCalls().Should().BeEmpty();
    }

    [Test]
    public void Only_the_invite_reference_is_exposed_to_the_organization_module()
    {
        typeof(IdentityBootstrapInvite).GetProperties().Select(property => property.Name)
            .Should().BeEquivalentTo([nameof(IdentityBootstrapInvite.InviteId), nameof(IdentityBootstrapInvite.Email),
                nameof(IdentityBootstrapInvite.ExpiresAt)]);
    }

    [Test]
    public void Inter_module_operations_are_not_mvc_routes()
    {
        var routes = typeof(IdentityModule).Assembly.GetTypes()
            .Where(type => typeof(ControllerBase).IsAssignableFrom(type))
            .SelectMany(type => type.GetCustomAttributes(typeof(RouteAttribute), false).Cast<RouteAttribute>())
            .Select(route => route.Template.TrimStart('/'));

        routes.Should().NotContain(route => route.StartsWith("internal/", StringComparison.OrdinalIgnoreCase));
    }

    private static IConfiguration CreateConfiguration() => new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = "Host=localhost;Database=identity_test;Username=test;Password=test",
            ["Storage:Avatars:Bucket"] = "avatars",
            ["Storage:Avatars:Endpoint"] = "http://avatars.example.test",
            ["Storage:Avatars:AccessKey"] = "test",
            ["Storage:Avatars:SecretKey"] = "test",
            ["Storage:Social:Bucket"] = "attachments",
            ["Storage:Social:Endpoint"] = "http://social.example.test"
        }).Build();
}
