using System.Net;
using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Sellevate.Api.Tests;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.RouteParity.Tests;

/// <summary>
/// Frozen at dfbe0abe from docs/contracts/http (methods, paths, policies), the controller
/// templates (route constraints) and the most specific proxy route (owner or internal).
/// Keep this independent of generated docs. Review changes here explicitly with each new API.
/// </summary>
[TestFixture]
public sealed class ApiRouteParityTests
{
    private readonly ApiFactory _factory = new(services =>
        services.Configure<MvcOptions>(options => options.Filters.Add(new StopBeforeModelBinding())));
    private RouteEndpoint[] _endpoints = null!;
    private Operation[] _baseline = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public void Start()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "http-routes.txt");
        _baseline = File.ReadAllLines(path).Select(Operation.Parse).ToArray();
        _client = _factory.CreateClient();
        _endpoints = _factory.Services.GetRequiredService<EndpointDataSource>()
            .Endpoints.OfType<RouteEndpoint>().ToArray();
    }

    [OneTimeTearDown]
    public async Task StopAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Test]
    public void Host_exposes_each_external_operation_once_with_the_same_owner_and_access()
    {
        var expected = _baseline.Where(operation => !operation.Internal).ToArray();
        expected.Should().HaveCount(337);
        expected.Select(operation => operation.Module).Distinct().Should().HaveCount(9);
        expected.Select(operation => (operation.Verb, operation.Template)).Should().OnlyHaveUniqueItems();

        var actual = _endpoints
            .Where(endpoint => endpoint.Metadata.GetMetadata<ControllerActionDescriptor>() != null)
            .SelectMany(Describe).ToArray();
        actual.Should().BeEquivalentTo(expected);
    }

    [Test]
    public void Only_liveness_and_readiness_bypass_the_controllers()
    {
        _endpoints.Where(endpoint => endpoint.Metadata.GetMetadata<ControllerActionDescriptor>() == null)
            .Select(endpoint => endpoint.RoutePattern.RawText).Should().BeEquivalentTo("/healthz", "/readyz");
    }

    [Test]
    public async Task Former_internal_endpoints_are_unreachable_even_with_the_key_and_an_administrator_token()
    {
        var closed = _baseline.Where(operation => operation.Internal).ToList();
        closed.Should().HaveCount(20);

        foreach (var operation in closed)
        {
            using var request = operation.Request();
            request.Headers.Add("X-Internal-Service-Secret", ApiFactory.LegacySecret);
            request.Headers.Authorization = ApiFactory.Bearer(Guid.NewGuid(), Guid.NewGuid(), "SuperAdmin");
            using var response = await _client.SendAsync(request);
            response.StatusCode.Should().Be(HttpStatusCode.NotFound, operation.ToString());
        }
    }

    [TestCase(null, null)]
    [TestCase("User", null)]
    [TestCase("User", "TenancyAdmin")]
    [TestCase("Admin", null)]
    [TestCase("SuperAdmin", null)]
    public async Task Each_public_URL_routes_to_the_expected_action_and_enforces_access(string? role, string? orgRole)
    {
        var bearer = role is null ? null : ApiFactory.Bearer(Guid.NewGuid(), Guid.NewGuid(), role, orgRole);
        foreach (var operation in _baseline.Where(operation => !operation.Internal))
        {
            using var request = operation.Request();
            request.Headers.Authorization = bearer;
            using var response = await _client.SendAsync(request);
            var expected = operation.ExpectedStatus(role, orgRole);
            response.StatusCode.Should().Be(expected, operation.ToString());
            if (expected == HttpStatusCode.OK)
            {
                (await response.Content.ReadAsStringAsync()).Should().Be(operation.Template, operation.ToString());
            }
        }
    }

    private static IEnumerable<Operation> Describe(RouteEndpoint endpoint)
    {
        var metadata = endpoint.Metadata;
        var controller = metadata.GetRequiredMetadata<ControllerActionDescriptor>();
        var module = controller.ControllerTypeInfo.Assembly.GetName().Name!.Split('.').Last();
        var access = metadata.GetOrderedMetadata<IAuthorizeData>()
            .Select(data => data.Policy ?? data.Roles ?? "JWT").Distinct().ToList();
        if (metadata.GetMetadata<IAllowAnonymous>() is not null)
        {
            access = ["Anonymous"];
        }

        if (metadata.GetMetadata<TenantScopedAttribute>() is not null)
        {
            access.Add("Tenant");
        }

        var permissions = access.Count == 0 ? "Default" : string.Join(',', access);
        return metadata.GetRequiredMetadata<IHttpMethodMetadata>().HttpMethods
            .Select(verb => new Operation(module, verb, "/" + endpoint.RoutePattern.RawText, permissions));
    }

    private sealed record Operation(string Module, string Verb, string Template, string Access)
    {
        public bool Internal => Access == "Internal";

        public HttpStatusCode ExpectedStatus(string? role, string? orgRole)
        {
            if (role is null)
            {
                return Access switch
                {
                    "Default" or "Anonymous" => HttpStatusCode.OK,
                    "Anonymous,Tenant" => HttpStatusCode.Forbidden,
                    _ => HttpStatusCode.Unauthorized,
                };
            }

            var allowed = Access.Split(',').All(policy => policy switch
            {
                "RequireSuperAdmin" => role == "SuperAdmin",
                "RequirePlatformAdmin" => role is "Admin" or "SuperAdmin",
                "RequireOrgAdmin" => role is "Admin" or "SuperAdmin" || orgRole == "TenancyAdmin",
                "Default" or "Anonymous" or "JWT" or "Tenant" => true,
                _ => throw new InvalidOperationException($"Unexpected policy {policy}"),
            });
            return allowed ? HttpStatusCode.OK : HttpStatusCode.Forbidden;
        }

        public static Operation Parse(string line)
        {
            var fields = line.Split(' ');
            return new Operation(fields[0], fields[1], fields[2], fields[3]);
        }

        public HttpRequestMessage Request()
            => new(new HttpMethod(Verb), Regex.Replace(Template, @"\{[^}]+\}", _ => Guid.NewGuid().ToString()));
    }

    // Exercise routing, JWT, authorization and tenant resolution, without invoking any business action.
    private sealed class StopBeforeModelBinding : IResourceFilter
    {
        public void OnResourceExecuting(ResourceExecutingContext context)
            => context.Result = new ContentResult { Content = "/" + context.ActionDescriptor.AttributeRouteInfo!.Template };

        public void OnResourceExecuted(ResourceExecutedContext context) { }
    }
}
