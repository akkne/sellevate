using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;

namespace Sellevate.Api.Tests;

/// <summary>Starts every application module, with no background writes, external endpoints or DDL.</summary>
internal sealed class ApiFactory(Action<IServiceCollection>? configure = null) : WebApplicationFactory<Program>
{
    public const string SigningKey = "api-tests-only-an-ephemeral-signing-key";
    public const string LegacySecret = "api-tests-only-internal-key";
    private const string Issuer = "sellevate-tests";
    private const string Audience = "sellevate-web-tests";

    protected override IHost CreateHost(IHostBuilder builder)
    {
        // Program reads these before builder.Build(). TestServer's ConfigureAppConfiguration runs later.
        builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Testing:Module"] = "",
            ["Database:Initialize"] = "false",
            ["BackgroundJobs:Enabled"] = "false",
            ["ConnectionStrings:Postgres"] = "Host=127.0.0.1;Port=1;Database=sellevate_monolith_tests;Username=fixture",
            ["ConnectionStrings:Redis"] = "127.0.0.1:1,connectRetry=0,connectTimeout=100",
            ["ConnectionStrings:AnalyticsRedis"] = "127.0.0.1:1,connectRetry=0,connectTimeout=100",
            ["ConnectionStrings:Mongo"] = "mongodb://127.0.0.1:1",
            ["Jwt:Key"] = SigningKey,
            ["Jwt:Issuer"] = Issuer,
            ["Jwt:Audience"] = Audience,
            ["Frontend:Url"] = "https://app.example.test/, http://localhost:3000",
            ["InternalAuth:ServiceSecret"] = LegacySecret,
            ["Metrics:Port"] = "0",
            ["Serilog:MinimumLevel:Default"] = "Warning",
        }));
        return base.CreateHost(builder);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseDefaultServiceProvider(options =>
        {
            options.ValidateScopes = true;
            options.ValidateOnBuild = true;
        });
        if (configure is not null)
        {
            builder.ConfigureServices(configure);
        }
    }

    public static AuthenticationHeaderValue Bearer(
        Guid user,
        Guid? organization = null,
        string role = "User",
        string? organizationRole = null,
        string signingKey = SigningKey,
        string issuer = Issuer,
        string audience = Audience,
        DateTime? expires = null)
    {
        var claims = new List<Claim> { new("sub", user.ToString()), new("role", role) };
        if (organization is { } organizationId)
        {
            claims.Add(new Claim("org_id", organizationId.ToString()));
        }

        if (organizationRole is not null)
        {
            claims.Add(new Claim("org_role", organizationRole));
        }

        var signing = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(issuer, audience, claims,
            expires: expires ?? DateTime.UtcNow.AddMinutes(10), signingCredentials: signing);
        return new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
    }
}
