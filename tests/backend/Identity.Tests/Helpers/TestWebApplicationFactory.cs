using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using Sellevate.BuildingBlocks.Email.Abstract;
using Sellevate.Identity.Contracts.Storage;
using Sellevate.Identity.Eventing;
using Sellevate.Identity.Features.Auth.Models;

namespace Sellevate.Identity.Tests.Helpers;

/// <summary>
/// Starts the monolith with the Identity module, a disposable PostgreSQL database and test adapters.
/// </summary>
public sealed class TestWebApplicationFactory(string connectionString) : WebApplicationFactory<global::Program>
{
    public RecordingEmailSender EmailSender { get; } = new();
    public RecordingUserEventPublisher UserEventPublisher { get; } = new();

    private static Dictionary<string, string?> BuildSettings(string connectionString) => new()
    {
        ["ConnectionStrings:Postgres"] = connectionString,
        ["ConnectionStrings:PostgresMigrations"] = connectionString,
        ["ConnectionStrings:PostgresSystem"] = connectionString,
        ["Testing:Module"] = "Identity",
        ["Database:Initialize"] = "true",
        ["Database:AllowCreate"] = "true",
        ["Database:Seed"] = "true",
        ["BackgroundJobs:Enabled"] = "false",
        ["Jwt:Key"] = JwtTestHelper.JwtKey,
        ["Jwt:Issuer"] = JwtTestHelper.JwtIssuer,
        ["Jwt:Audience"] = JwtTestHelper.JwtAudience,
        ["Google:ClientId"] = "test-google-client-id",
        ["MailerSend:ApiToken"] = "",
        ["MailerSend:FromEmail"] = "noreply@test.com",
        ["SuperAdmin:Email"] = "superadmin@test.com",
        ["SuperAdmin:Password"] = "SuperAdmin123!",
        ["SuperAdmin:DisplayName"] = "Test SuperAdmin",
        ["Storage:Avatars:Endpoint"] = "http://localhost:9000",
        ["Storage:Avatars:Bucket"] = "identity-tests",
        ["Storage:Avatars:AccessKey"] = "minioadmin",
        ["Storage:Avatars:SecretKey"] = "minioadmin",
    };

    public static void ExportSettingsToEnvironment(string connectionString)
    {
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Testing");
        foreach (var (key, value) in BuildSettings(connectionString))
        {
            Environment.SetEnvironmentVariable(key.Replace(":", "__"), value);
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(BuildSettings(connectionString));
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(EmailSender);

            services.RemoveAll<IUserEventPublisher>();
            services.AddSingleton<IUserEventPublisher>(UserEventPublisher);

            services.RemoveAll<IObjectStorage>();
            var storage = Substitute.For<IObjectStorage>();
            storage.ExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
            services.AddSingleton(storage);
        });
    }

    public HttpClient CreateAuthenticatedClient(Guid userId, string email, string displayName,
        UserRole role = UserRole.User, Guid? organizationId = null, string? orgRole = null)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        var token = JwtTestHelper.BuildToken(userId, email, displayName, role, organizationId, orgRole);
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public HttpClient CreateOrganizationAdminClient(
        Guid userId,
        Guid organizationId,
        string email = "orgadmin@test.com",
        string organizationRole = "TenancySuperAdmin")
        => CreateAuthenticatedClient(userId, email, "Org Admin", UserRole.User, organizationId, organizationRole);
}
