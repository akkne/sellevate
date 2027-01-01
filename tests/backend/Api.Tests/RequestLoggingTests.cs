using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NUnit.Framework;
using Sellevate.Identity.Features.Invites.Services.Abstract;
using Serilog;
using Serilog.Context;
using Serilog.Core;
using Serilog.Events;

namespace Sellevate.Api.Tests;

[TestFixture]
public sealed class RequestLoggingTests
{
    [Test]
    public async Task Invite_failure_keeps_diagnostics_without_the_token_or_the_provider_payload()
    {
        const string token = "invitation-value-must-be-private";
        const string address = "private-invitation@example.test";
        var invites = Substitute.For<IInviteService>();
        invites.ValidateAsync(token, Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException($"Provider returned {address} {token}")));
        var sink = new CaptureSink();
        await using var application = new ApiFactory(services =>
        {
            services.AddSingleton(invites);
            services.AddSingleton<ILogEventSink>(sink);
        });
        using var client = application.CreateClient();
        using var response = await client.GetAsync($"/auth/invites/{token}/status");
        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        var log = string.Join("\n", sink.Events.Select(entry =>
            $"{entry.RenderMessage()} {entry.Exception} {string.Join(" ", entry.Properties.Values)}"));
        log.Should().Contain(nameof(InvalidOperationException)).And.Contain("GetInviteStatus");
        log.Should().NotContain(token).And.NotContain(address);
    }

    [TestCase("auth/invites/{token}/accept")]
    [TestCase("auth/invites/{token}/status")]
    [TestCase(null)]
    public void Shared_logs_keep_the_route_without_the_invitation_token(string? template)
    {
        const string token = "test-invitation-should-not-be-logged";
        var context = new DefaultHttpContext();
        context.Request.Path = $"/auth/invites/{token}/accept";
        if (template is not null)
        {
            context.SetEndpoint(new RouteEndpoint(static _ => Task.CompletedTask,
                RoutePatternFactory.Parse(template), 0, EndpointMetadataCollection.Empty, template));
        }

        var sink = new CaptureSink();
        var accessor = new HttpContextAccessor { HttpContext = context };
        using var logger = new LoggerConfiguration()
            .Enrich.FromLogContext()
            .Enrich.With(new RequestRouteEnricher(accessor))
            .WriteTo.Sink(sink)
            .CreateLogger();
        using (LogContext.PushProperty("RequestPath", context.Request.Path.Value))
        {
            logger.Warning("Invitation declined");
            logger.Information("HTTP {Method} {RequestPath} responded {StatusCode}", "POST", context.Request.Path.Value, 404);
        }

        accessor.HttpContext = null;
        logger.Warning("Background operation");
        sink.Events.Should().HaveCount(3);
        foreach (var entry in sink.Events.Take(2))
        {
            entry.RenderMessage().Should().NotContain(token);
            entry.Properties["RequestPath"].Should().BeEquivalentTo(new ScalarValue(template ?? "unmatched"));
            entry.Properties.Values.Select(value => value.ToString()).Should().NotContain(value => value.Contains(token));
        }

        sink.Events[2].Properties.Should().NotContainKey("RequestPath");
    }

    private sealed class CaptureSink : ILogEventSink
    {
        internal List<LogEvent> Events { get; } = [];

        public void Emit(LogEvent logEvent) => Events.Add(logEvent);
    }
}
