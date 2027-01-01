using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi.Models;
using NUnit.Framework;
using Sellevate.Ai.Features.Dialog.Models;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Company.Features.Companies.Models;
using Sellevate.Identity.Features.Auth.Models;
using Sellevate.Organization.Features.Organizations.Models;
using Sellevate.Social.Features.Friends.Models;
using Swashbuckle.AspNetCore.Swagger;

namespace Sellevate.Api.Tests;

[TestFixture]
public sealed class ApiHostTests
{
    private readonly ApiFactory _factory = new();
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
    public async Task Health_is_local_and_readiness_checks_both_redis_instances_mongo_and_postgres()
    {
        var response = await _client.GetFromJsonAsync<JsonElement>("/healthz");
        response.GetProperty("status").GetString().Should().Be("Healthy");
        response.GetProperty("checks").GetArrayLength().Should().Be(0);

        var options = _factory.Services.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value;
        options.Registrations.Where(check => check.Tags.Contains("ready")).Select(check => check.Name)
            .Should().BeEquivalentTo("postgres", "mongo", "redis", "analytics-redis");
    }

    [Test]
    public async Task Host_registers_one_authentication_scheme_and_starts_without_application_workers()
    {
        var schemes = _factory.Services.GetRequiredService<IAuthenticationSchemeProvider>();
        (await schemes.GetAllSchemesAsync()).Select(scheme => scheme.Name).Should().Equal("Bearer");

        var workers = _factory.Services.GetServices<IHostedService>().Select(service => service.GetType())
            .Where(type => type.Namespace?.StartsWith("Sellevate.", StringComparison.Ordinal) == true
                || type.Namespace?.StartsWith("Hangfire", StringComparison.Ordinal) == true);
        workers.Select(type => type.Name).Should().BeSubsetOf(["DialogWeightsInitializer"]);
        _factory.Services.GetRequiredService<IConfiguration>().GetSection("ReverseProxy").Exists().Should().BeFalse();
    }

    [Test]
    public void The_host_registers_each_historical_delivery_once_except_the_inline_learning_threshold()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "subscriptions.json");
        var baseline = JsonSerializer.Deserialize<Dictionary<string, string[]>>(File.ReadAllText(path))!;
        var expected = baseline.SelectMany(group => group.Value.Select(topic => (group.Key, topic))).ToList();
        expected.Should().HaveCount(49);
        expected.Remove(("learning-service", "exercise.completed")).Should().BeTrue();

        var actual = _factory.Services.GetServices<LocalEventHandler>()
            .SelectMany(handler => handler.Subscriptions.Select(topic =>
                (handler.GetType().Assembly.GetName().Name!.Split('.').Last().ToLowerInvariant() + "-service", topic)))
            .ToList();
        actual.Should().OnlyHaveUniqueItems().And.BeEquivalentTo(expected);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task All_seven_modules_use_a_single_connection_pool_per_role(bool system)
    {
        await using var factory = new ApiFactory();
        var config = factory.Services.GetRequiredService<IConfiguration>();
        config["ConnectionStrings:PostgresSystem"] = "Host=127.0.0.1;Port=1;Database=sellevate_monolith_tests;Username=jobs";
        var expected = PostgresConnectionStrings.Workload(config, system);
        expected.Should().NotBe(PostgresConnectionStrings.Workload(config, !system));
        await using var scope = factory.Services.CreateAsyncScope();
        if (system)
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().EnterSystemMode();
        }

        var contexts = ApiModules.Select(null).SelectMany(module => module.Assembly.DefinedTypes)
            .Where(type => !type.IsAbstract && typeof(DbContext).IsAssignableFrom(type)).ToArray();
        contexts.Should().HaveCount(7);
        foreach (var type in contexts)
        {
            var context = (DbContext)scope.ServiceProvider.GetRequiredService(type);
            context.Database.GetConnectionString().Should().Be(expected, "{0} shares the pool", type.Name);
        }
    }

    [Test]
    public async Task All_controller_constructors_and_action_injections_pass_dependency_validation()
    {
        // Include constructors in ValidateOnBuild without calling them or connecting to any store.
        await using var factory = new ApiFactory(services => services.AddControllers().AddControllersAsServices());
        var known = factory.Services.GetRequiredService<IServiceProviderIsService>();
        var actions = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Select(endpoint => endpoint.Metadata.GetMetadata<ControllerActionDescriptor>())
            .OfType<ControllerActionDescriptor>().ToArray();
        actions.Should().NotBeEmpty();
        actions.Select(action => action.ControllerTypeInfo.AsType()).Distinct()
            .Where(type => !known.IsService(type)).Should().BeEmpty();
        actions.SelectMany(action => action.Parameters)
            .Where(parameter => parameter.BindingInfo?.BindingSource == Microsoft.AspNetCore.Mvc.ModelBinding.BindingSource.Services)
            .Select(parameter => parameter.ParameterType).Distinct()
            .Where(type => !known.IsService(type)).Should().BeEmpty();
    }

    [TestCase("/metrics")]
    [TestCase("/swagger/index.html")]
    [TestCase("/swagger/v1/swagger.json")]
    [TestCase("/unknown/route")]
    [TestCase("/admin/program")]
    [TestCase("/companies/wrong-guid")]
    public async Task No_public_metrics_development_docs_or_fallback(string path)
    {
        using var response = await _client.GetAsync(path);
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [TestCase("http://localhost:3000", "/unknown", HttpStatusCode.NotFound)]
    [TestCase("https://app.example.test", "/lessons", HttpStatusCode.Unauthorized)]
    [TestCase("https://app.example.test", "/healthz", HttpStatusCode.OK)]
    public async Task Trusted_origins_can_read_success_and_error_responses(string origin, string path, HttpStatusCode code)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("Origin", origin);
        using var response = await _client.SendAsync(request);
        response.StatusCode.Should().Be(code);
        response.Headers.GetValues("Access-Control-Allow-Origin").Should().Equal(origin);
        response.Headers.GetValues("Access-Control-Allow-Credentials").Should().Equal("true");
        response.Headers.Vary.Should().Contain("Origin");
    }

    [TestCase(null)]
    [TestCase("null")]
    [TestCase("https://app.example.test.attacker.invalid")]
    [TestCase("http://app.example.test")]
    public async Task Missing_or_untrusted_origin_does_not_receive_a_credential_grant(string? origin)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/unknown");
        if (origin is not null)
        {
            request.Headers.Add("Origin", origin);
        }

        using var response = await _client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();
        response.Headers.Contains("Access-Control-Allow-Credentials").Should().BeFalse();
    }

    [Test]
    public async Task Browser_preflight_allows_authenticated_cross_origin_requests_before_JWT_validation()
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/companies");
        request.Headers.Add("Origin", "https://app.example.test");
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type,idempotency-key");
        using var response = await _client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        response.Headers.GetValues("Access-Control-Allow-Origin").Should().Equal("https://app.example.test");
        response.Headers.GetValues("Access-Control-Allow-Credentials").Should().Equal("true");
        response.Headers.GetValues("Access-Control-Allow-Methods").Should().Contain("POST");
        string.Join(',', response.Headers.GetValues("Access-Control-Allow-Headers"))
            .Split(',', StringSplitOptions.TrimEntries).Should().BeEquivalentTo("authorization", "content-type", "idempotency-key");
    }

    [Test]
    public async Task Development_schema_reflects_validation_on_record_constructor_parameters()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["Jwt:Key"] = ApiFactory.SigningKey;
        builder.Services.AddApiHttp(builder.Configuration, ApiModules.Select(null), development: true);
        await using var application = builder.Build();
        application.MapControllers();
        var document = application.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");
        var reminder = document.Paths["/admin/assignments/{assignmentId}/remind"].Operations[OperationType.Post];
        var key = reminder.Parameters.Single(parameter =>
            parameter.In == ParameterLocation.Header && parameter.Name == "Idempotency-Key");
        key.Required.Should().BeFalse();
        key.Schema.Type.Should().Be("string");
        var schemas = document.Components.Schemas;
        var create = schemas["Sellevate.Learning.Features.DialogReviews.Models.CreateScoreDisputeRequestDto"];
        create.Required.Should().BeEquivalentTo("comment", "sessionId");
        create.Properties["comment"].Nullable.Should().BeFalse();
        create.Properties["comment"].MinLength.Should().Be(1);
        create.Properties["quotedText"].Nullable.Should().BeTrue();
        var update = schemas["Sellevate.Learning.Features.DialogReviews.Models.ResolveScoreDisputeRequestDto"];
        update.Required.Should().Equal("outcome");
        var company = schemas[typeof(CreateCompanyRequestDto).FullName!];
        company.Required.Should().Equal("name");
        company.Properties["name"].MaxLength.Should().BePositive();
    }

    [Test]
    public void Module_enum_encodings_survive_shared_MVC_options()
    {
        var json = _factory.Services.GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions;
        JsonSerializer.Serialize(DialogSessionStatus.Completed, json).Should().Be("\"Completed\"");
        JsonSerializer.Serialize(CompanyStatus.DealWon, json).Should().Be("\"DealWon\"");
        JsonSerializer.Serialize(OrganizationStatus.Suspended, json).Should().Be("\"Suspended\"");
        JsonSerializer.Serialize(BuildingBlocks.Contracts.Ai.PersonaDifficulty.Easy, json).Should().Be("\"Easy\"");
        JsonSerializer.Serialize(UserRole.SuperAdmin, json).Should().Be("2");
        JsonSerializer.Serialize(FriendshipStatus.Accepted, json).Should().Be("1");
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("INJECTED_FROM_ENV")]
    [TestCase("CHANGE_ME_AT_LEAST_32_CHARS_LONG_SECRET")]
    [TestCase("   replace_with_an_unpredictable_signing_key")]
    [TestCase("Injected_From_Env_Placeholder_Not_Set")]
    [TestCase("1234567890123456789012345678901")]
    public void Missing_short_or_placeholder_signing_key_blocks_host_startup(string? key)
    {
        var config = new ConfigurationManager { ["Jwt:Key"] = key };
        FluentActions.Invoking(() => new ServiceCollection().AddApiHttp(config, [], development: false))
            .Should().Throw<InvalidOperationException>().WithMessage("*Jwt:Key*");
    }
}
