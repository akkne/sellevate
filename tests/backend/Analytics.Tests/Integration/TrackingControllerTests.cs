using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NUnit.Framework;
using Sellevate.Analytics.Features.Tracking;
using Sellevate.Analytics.Tests.Helpers;
using StackExchange.Redis;

namespace Sellevate.Analytics.Tests.Integration;

[TestFixture]
[Category("Integration")]
public sealed class TrackingControllerTests
{
    private static readonly Guid OrganizationId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private AnalyticsWebApplicationFactory _factory = null!;

    [SetUp]
    public void SetUp()
    {
        _factory = new AnalyticsWebApplicationFactory();
    }

    [TearDown]
    public void TearDown()
    {
        _factory.Dispose();
    }

    [Test]
    public async Task TrackEvent_Unauthenticated_Returns401()
    {
        var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/tracking/events",
            new { @event = "page_view", page = "tree" });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task TrackEvent_ValidTokenAndUnknownEvent_Returns400()
    {
        var client = _factory.CreateAuthenticatedClient();

        var response = await client.PostAsJsonAsync(
            "/tracking/events",
            new { @event = "totally_unknown_event_xyz", page = "tree" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    /// <summary>
    /// An empty body must never reach <c>TryRecord(null)</c>: the endpoint answers 400, not 500.
    /// </summary>
    [Test]
    public async Task TrackEvent_NullBody_Returns400()
    {
        var client = _factory.CreateAuthenticatedClient();

        var response = await client.PostAsync(
            "/tracking/events",
            new StringContent(string.Empty, System.Text.Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task TrackEvent_PageView_Returns204()
    {
        var client = _factory.CreateAuthenticatedClient();

        var response = await client.PostAsJsonAsync(
            "/tracking/events",
            new { @event = "page_view", page = "tree" });

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Ping_Unauthenticated_Returns401()
    {
        var client = _factory.CreateClient();

        var response = await client.PostAsync("/tracking/presence/ping", content: null);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Test]
    public void TrackingController_ExposesExactlyTwoPostRoutes()
    {
        var endpoints = _factory.Services.GetRequiredService<EndpointDataSource>()
            .Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<ControllerActionDescriptor>()?.ControllerTypeInfo.AsType()
                == typeof(TrackingController))
            .SelectMany(endpoint => endpoint.Metadata.GetRequiredMetadata<HttpMethodMetadata>().HttpMethods
                .Select(method => $"{method} {endpoint.RoutePattern.RawText}"));
        endpoints.Should().BeEquivalentTo(["POST tracking/events", "POST tracking/presence/ping"]);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Ping_UsesOnlySignedIdentityAndTenantClaims(bool spoofHeaders)
    {
        var userId = Guid.NewGuid();
        var client = _factory.CreateAuthenticatedClient(userId, OrganizationId);
        if (spoofHeaders)
        {
            client.DefaultRequestHeaders.Add("X-User-Id", Guid.NewGuid().ToString());
            client.DefaultRequestHeaders.Add("X-Organization-Id", Guid.NewGuid().ToString());
        }

        var response = await client.PostAsync("/tracking/presence/ping", content: null);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await _factory.PresenceTracker.Received(1).MarkSeenAsync(
            OrganizationId, userId.ToString(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Ping_WithoutOrganizationClaim_RejectsForgedOrganizationAndRole()
    {
        var client = _factory.CreateAuthenticatedClient();
        client.DefaultRequestHeaders.Add("X-Organization-Id", OrganizationId.ToString());
        client.DefaultRequestHeaders.Add("X-User-Role", "SuperAdmin");

        var response = await client.PostAsync("/tracking/presence/ping", content: null);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await _factory.PresenceTracker.DidNotReceiveWithAnyArgs().MarkSeenAsync(default, default!);
    }

    [Test]
    public async Task Ping_WithoutSubject_RejectsForgedUser()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", JwtTestHelper.BuildToken(null, OrganizationId));
        client.DefaultRequestHeaders.Add("X-User-Id", Guid.NewGuid().ToString());

        var response = await client.PostAsync("/tracking/presence/ping", content: null);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        await _factory.PresenceTracker.DidNotReceiveWithAnyArgs().MarkSeenAsync(default, default!);
    }

    [Test]
    public async Task Ping_WhenRedisFails_RemainsBestEffort()
    {
        _factory.PresenceTracker.MarkSeenAsync(OrganizationId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new RedisConnectionException(ConnectionFailureType.UnableToConnect, "Unavailable")));
        var client = _factory.CreateAuthenticatedClient(Guid.NewGuid(), OrganizationId);

        var response = await client.PostAsync("/tracking/presence/ping", content: null);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }
}
