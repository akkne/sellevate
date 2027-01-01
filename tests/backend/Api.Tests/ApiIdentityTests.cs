using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Identity;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.Api.Tests;

[TestFixture]
public sealed class ApiIdentityTests
{
    private readonly ApiFactory _factory = new(services =>
        services.Configure<MvcOptions>(options => options.Filters.Add(new IdentityProbe())));
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public void Start() => _client = _factory.CreateClient();

    [OneTimeTearDown]
    public async Task StopAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Test]
    public async Task Anonymous_requests_do_not_keep_any_client_supplied_identity_headers()
    {
        using var request = SpoofedRequest(HttpMethod.Post, "/auth/login");
        using var response = await _client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var identity = await response.Content.ReadFromJsonAsync<Snapshot>();
        identity.Should().Be(new Snapshot(null, null, null, false, false, false));
    }

    [TestCase("missing")]
    [TestCase("malformed")]
    [TestCase("expired")]
    [TestCase("issuer")]
    [TestCase("audience")]
    [TestCase("signature")]
    public async Task Invalid_token_never_falls_back_to_headers(string error)
    {
        var user = Guid.NewGuid();
        var organization = Guid.NewGuid();
        using var request = SpoofedRequest(HttpMethod.Get, "/lessons");
        request.Headers.Authorization = error switch
        {
            "missing" => null,
            "malformed" => new AuthenticationHeaderValue("Bearer", "invalid"),
            "expired" => ApiFactory.Bearer(user, organization, expires: DateTime.UtcNow.AddHours(-1)),
            "issuer" => ApiFactory.Bearer(user, organization, issuer: "other"),
            "audience" => ApiFactory.Bearer(user, organization, audience: "other"),
            "signature" => ApiFactory.Bearer(user, organization, signingKey: ApiFactory.SigningKey + "other"),
            _ => throw new ArgumentOutOfRangeException(nameof(error)),
        };

        using var response = await _client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.Select(value => value.Scheme).Should().Equal("Bearer");
    }

    [TestCase("/lessons")]
    [TestCase("/admin/users")]
    [TestCase("/memberships")]
    public async Task Forged_admin_and_organization_headers_cannot_elevate_a_personal_account(string path)
    {
        using var request = SpoofedRequest(HttpMethod.Get, path);
        request.Headers.Authorization = ApiFactory.Bearer(Guid.NewGuid());
        using var response = await _client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Concurrent_requests_get_distinct_scopes_bound_to_their_own_signed_claims()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var firstOrg = Guid.NewGuid();
        var secondOrg = Guid.NewGuid();
        var snapshots = await Task.WhenAll(ReadScopeAsync(first, firstOrg), ReadScopeAsync(second, secondOrg));

        snapshots.Should().Equal(
            new Snapshot(first.ToString(), "User", firstOrg, false, false, false),
            new Snapshot(second.ToString(), "User", secondOrg, false, false, false));
    }

    [Test]
    public async Task Platform_role_does_not_grant_system_mode_or_fabricate_membership()
    {
        var user = Guid.NewGuid();
        using var request = SpoofedRequest(HttpMethod.Get, "/admin/users");
        request.Headers.Authorization = ApiFactory.Bearer(user, role: "SuperAdmin");
        using var response = await _client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var identity = await response.Content.ReadFromJsonAsync<Snapshot>();
        identity.Should().Be(new Snapshot(user.ToString(), "SuperAdmin", null, true, false, false));
    }

    private async Task<Snapshot?> ReadScopeAsync(Guid user, Guid organization)
    {
        using var request = SpoofedRequest(HttpMethod.Get, "/companies");
        request.Headers.Authorization = ApiFactory.Bearer(user, organization);
        using var response = await _client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<Snapshot>();
    }

    private static HttpRequestMessage SpoofedRequest(HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("x-user-id", Guid.NewGuid().ToString());
        request.Headers.Add("X-User-Role", "SuperAdmin");
        request.Headers.Add("X-Organization-Id", Guid.NewGuid().ToString());
        request.Headers.Add("X-Internal-Service-Secret", ApiFactory.LegacySecret);
        return request;
    }

    private sealed record Snapshot(
        string? UserId, string? Role, Guid? OrganizationId, bool Platform, bool System, bool HasLegacyHeaders);

    private sealed class IdentityProbe : IAsyncResourceFilter
    {
        private readonly TaskCompletionSource _both = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _waiting;

        public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
        {
            var http = context.HttpContext;
            if (http.Request.Path == "/companies")
            {
                if (Interlocked.Increment(ref _waiting) == 2)
                {
                    _both.SetResult();
                }

                await _both.Task.WaitAsync(TimeSpan.FromSeconds(10), http.RequestAborted);
            }

            var tenant = http.RequestServices.GetRequiredService<ITenantContext>();
            var headers = http.Request.Headers;
            context.Result = new JsonResult(new Snapshot(
                IdentityHeaders.ResolveUserId(http.User), IdentityHeaders.ResolveRole(http.User),
                tenant.OrganizationId, tenant.IsPlatformWide, tenant.IsSystem,
                headers.ContainsKey(IdentityHeaders.UserId) || headers.ContainsKey(IdentityHeaders.UserRole)
                || headers.ContainsKey(IdentityHeaders.OrganizationId) || headers.ContainsKey("X-Internal-Service-Secret")));
        }
    }
}
