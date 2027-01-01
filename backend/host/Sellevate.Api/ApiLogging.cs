using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc.Controllers;
using Sellevate.Identity;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Sinks.Grafana.Loki;

namespace Sellevate.Api;

internal static class ApiLogging
{
    internal static void AddApiLogging(this WebApplicationBuilder builder)
    {
        builder.Host.UseSerilog((context, services, logger) =>
        {
            var accessor = services.GetRequiredService<IHttpContextAccessor>();
            logger.ReadFrom.Configuration(context.Configuration)
                .ReadFrom.Services(services)
                .WriteTo.Console()
                .Enrich.FromLogContext()
                .Enrich.With(new RequestRouteEnricher(accessor))
                .Filter.ByExcluding(entry => IsRawIdentityException(entry, accessor.HttpContext))
                .Enrich.WithProperty("Application", "Sellevate.Api");
            if (context.Configuration["Logging:Loki:Url"] is { Length: > 0 } url
                && !context.HostingEnvironment.IsEnvironment("Testing"))
            {
                logger.WriteTo.GrafanaLoki(url, labels:
                [
                    new LokiLabel { Key = "service", Value = "sellevate-api" },
                    new LokiLabel { Key = "env", Value = context.HostingEnvironment.EnvironmentName },
                ]);
            }
        });
    }

    /// <summary>
    /// The framework emits a raw exception before Identity's handler records a safe diagnostic.
    /// Other modules still need their ordinary exception diagnostics.
    /// </summary>
    private static bool IsRawIdentityException(LogEvent entry, HttpContext? context) =>
        entry.Exception is not null
        && entry.Properties.TryGetValue(Constants.SourceContextPropertyName, out var source)
        && source is ScalarValue { Value: "Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware" }
        && context?.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>()
            ?.ControllerTypeInfo.Assembly == typeof(IdentityModule).Assembly;
}

/// <summary>
/// Both request completion and the ASP.NET logging scope can contain the raw invitation token.
/// Only route templates are suitable for the shared console and Loki stream.
/// </summary>
internal sealed class RequestRouteEnricher(IHttpContextAccessor accessor) : ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        if (logEvent.Properties.ContainsKey("RequestPath"))
        {
            var context = accessor.HttpContext;
            var route = (context?.Features.Get<IExceptionHandlerFeature>()?.Endpoint ?? context?.GetEndpoint()) as RouteEndpoint;
            logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty(
                "RequestPath", route?.RoutePattern.RawText ?? "unmatched"));
        }
    }
}
