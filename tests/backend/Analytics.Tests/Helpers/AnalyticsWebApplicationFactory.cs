using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using Sellevate.Analytics.Features.Presence.Services.Abstract;

namespace Sellevate.Analytics.Tests.Helpers;

/// <summary>Exercise the real API routing, authentication and tenant middleware without external stores.</summary>
public sealed class AnalyticsWebApplicationFactory : WebApplicationFactory<global::Program>
{
    public IPresenceTracker PresenceTracker { get; } = Substitute.For<IPresenceTracker>();

    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Testing:Module"] = "Analytics",
            ["BackgroundJobs:Enabled"] = "false",
            ["Database:Initialize"] = "false",
            ["Metrics:Port"] = "0",
            ["Jwt:Key"] = JwtTestHelper.JwtKey,
            ["Jwt:Issuer"] = JwtTestHelper.JwtIssuer,
            ["Jwt:Audience"] = JwtTestHelper.JwtAudience,
        }));
        return base.CreateHost(builder);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IPresenceTracker>();
            services.AddSingleton(PresenceTracker);
        });
    }

    public HttpClient CreateAuthenticatedClient(Guid? userId = null, Guid? organizationId = null)
    {
        var client = CreateClient();
        var token = JwtTestHelper.BuildToken(userId ?? Guid.NewGuid(), organizationId);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
