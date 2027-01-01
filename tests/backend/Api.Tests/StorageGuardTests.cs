using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Persistence;

namespace Sellevate.Api.Tests;

[TestFixture]
public sealed class StorageGuardTests
{
    private static readonly SqlModule[] Modules = ApiModules.Select(null)
        .Select(module => module.Storage).OfType<SqlModule>().ToArray();

    [Test]
    public void All_seven_histories_accept_an_exact_import_and_require_a_fully_migrated_runtime()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "source.json");
        using var source = JsonDocument.Parse(File.ReadAllText(path));
        Modules.Should().HaveCount(7);
        Modules.Select(module => module.Schema).Should().BeEquivalentTo(
            source.RootElement.EnumerateObject().Select(property => property.Name));

        foreach (var module in Modules)
        {
            var before = source.RootElement.GetProperty(module.Schema).GetProperty("migrations")
                .Deserialize<string[]>()!;
            module.Migrations[before.Length].Should().EndWith("_ModuleSchema");
            module.Validate(before, hasLegacyQueue: false, migrating: true, allowCreate: false);
            module.Validate(module.Migrations, hasLegacyQueue: false, migrating: false, allowCreate: false);

            Reject(module, before, migrating: false);
            Reject(module, before[..^1]);
            Reject(module, before, hasLegacyQueue: true);
            Reject(module, module.Migrations, hasLegacyQueue: true, migrating: false);
            Reject(module, module.Migrations, hasLegacyQueue: true, allowCreate: true);
            Reject(module, [.. module.Migrations, "99999999999999_FutureRelease"]);
            Reject(module, ["00000000000000_ForeignMigration", .. module.Migrations[1..]], allowCreate: true);
        }
    }

    [Test]
    public void Runtime_permissions_cover_only_current_entities_and_the_tenant_tables_require_rls()
    {
        using var source = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "source.json")));
        foreach (var module in Modules)
        {
            var tables = source.RootElement.GetProperty(module.Schema).GetProperty("tables").Deserialize<List<string>>()!;
            tables.Remove("OutboxMessages");
            if (module.Schema == "learning")
            {
                tables.Add("AssignmentReminderRequests");
            }

            if (module.Schema == "gamification")
            {
                tables.Add("CompletedActivities");
            }

            module.Tables.Should().BeEquivalentTo(tables);
            module.ProtectedTables.Should().NotBeEmpty().And.BeSubsetOf(module.Tables);
        }

        Modules.Sum(module => module.ProtectedTables.Length).Should().Be(52);
    }

    [Test]
    public void New_installation_can_resume_from_prefixes_but_not_skip_or_reorder_migrations()
    {
        foreach (var module in Modules)
        {
            module.Validate([], hasLegacyQueue: false, migrating: true, allowCreate: true);
            for (var i = 1; i < module.Migrations.Length; ++i)
            {
                module.Validate(module.Migrations[..i], hasLegacyQueue: false, migrating: true, allowCreate: true);
            }

            Reject(module, module.Migrations[1..], allowCreate: true);
            Reject(module, module.Migrations.Reverse().ToArray(), allowCreate: true);
            Reject(module, [], migrating: false, allowCreate: true);
        }
    }

    [Test]
    public void Missing_module_boundary_fails_closed_even_when_creating_a_database()
    {
        var unknown = Modules[0] with { Migrations = ["20261231000000_Initial"] };
        Reject(unknown, [], allowCreate: true);
        Reject(unknown, unknown.Migrations, migrating: false);
    }

    [Test]
    public async Task Seed_without_an_explicit_new_installation_fails_before_connecting()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.Configuration["Database:Seed"] = "true";
        builder.Configuration["Database:AllowCreate"] = "false";
        await using var application = builder.Build();
        var database = new ModuleDatabase(ApiModules.Select(null));
        await FluentActions.Awaiting(() => database.InitializeAsync(application))
            .Should().ThrowAsync<InvalidOperationException>().WithMessage("*seed*");
        FluentActions.Invoking(() => database.SinceUtc).Should().Throw<InvalidOperationException>();
    }

    [TestCase("identity")]
    [TestCase("ORGANIZATION")]
    [TestCase("company")]
    [TestCase("social")]
    [TestCase("gamification")]
    [TestCase("learning")]
    [TestCase("Ai")]
    [TestCase("sallevate")]
    [TestCase("postgres")]
    [TestCase("template0")]
    [TestCase("template1")]
    [TestCase("sellevate_build_copy")]
    [TestCase("sellevate_monolith_")]
    [TestCase("sellevate_monolith_Prod")]
    [TestCase("sellevate_monolith_copy-1")]
    [TestCase("sellevate_monolith_1234567890123456789012345678901")]
    [TestCase("monolith")]
    [TestCase("")]
    public void Legacy_and_temporary_databases_cannot_be_application_targets(string name)
    {
        var config = new ConfigurationManager();
        config["ConnectionStrings:Postgres"] = $"Host=db;Database={name}";
        FluentActions.Invoking(() => ModulePostgres.ValidateTargets(config))
            .Should().Throw<InvalidOperationException>();
    }

    [TestCase("PostgresMigrations", "Host=other;Database=sellevate_monolith")]
    [TestCase("PostgresMigrations", "Host=db;Database=sellevate_monolith;Port=5433")]
    [TestCase("PostgresSystem", "Host=db;Database=sellevate_monolith_other")]
    [TestCase("PostgresSystem", "Host=other;Database=sellevate_monolith")]
    public void All_roles_must_use_the_same_database(string role, string connection)
    {
        var config = new ConfigurationManager();
        config["ConnectionStrings:Postgres"] = "Host=db;Database=sellevate_monolith;Username=api";
        config[$"ConnectionStrings:{role}"] = "Host=DB;Database=sellevate_monolith;Username=other";
        ModulePostgres.ValidateTargets(config);

        config[$"ConnectionStrings:{role}"] = connection;
        FluentActions.Invoking(() => ModulePostgres.ValidateTargets(config))
            .Should().Throw<InvalidOperationException>();
    }

    private static void Reject(
        SqlModule module,
        string[] applied,
        bool hasLegacyQueue = false,
        bool migrating = true,
        bool allowCreate = false)
        => FluentActions.Invoking(() => module.Validate(applied, hasLegacyQueue, migrating, allowCreate))
            .Should().Throw<InvalidOperationException>().WithMessage($"*{module.Schema}*");
}
