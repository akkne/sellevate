using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NUnit.Framework;
using Sellevate.BuildingBlocks.DependencyInjection;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.BuildingBlocks.Tests.Persistence;

[TestFixture]
public sealed class ModulePostgresTests
{
    private const string Runtime = "Host=postgres;Database=sellevate_monolith;Username=app;Search Path=public";
    private const string SystemRole = "Host=postgres;Database=sellevate_monolith;Username=jobs";
    private const string Ddl = "Host=postgres;Database=sellevate_monolith;Username=ddl";

    [TestCase("identity")]
    [TestCase("organization")]
    [TestCase("social")]
    [TestCase("company")]
    [TestCase("ai")]
    [TestCase("learning")]
    [TestCase("gamification")]
    [TestCase("sellevate_build_9c46")]
    [TestCase("my_previous_custom_db")]
    [TestCase("sellevate_monolith_")]
    [TestCase("sellevate_monolith_wrong-name")]
    [TestCase("sellevate_monolith_1234567890123456789012345678901")]
    [TestCase("template1")]
    [TestCase("postgres")]
    [TestCase("")]
    public void Never_start_on_a_source_or_unverified_staging_database(string name)
    {
        var config = Configuration(runtime: $"Host=postgres;Database={name}");
        Action validate = () => ModulePostgres.ValidateTargets(config);
        validate.Should().Throw<InvalidOperationException>();
    }

    [TestCase("Host=postgres;Database=identity")]
    [TestCase("Host=other;Database=sellevate_monolith")]
    [TestCase("Host=postgres;Database=sellevate_monolith;Port=6543")]
    public void Refuse_split_targets_for_ddl_or_workers(string different)
    {
        Action migrate = () => ModulePostgres.ValidateTargets(Configuration(ddl: different));
        Action work = () => ModulePostgres.ValidateTargets(Configuration(jobs: different));
        migrate.Should().Throw<InvalidOperationException>();
        work.Should().Throw<InvalidOperationException>();
    }

    [TestCase(false, "app")]
    [TestCase(true, "jobs")]
    public void Registered_context_is_scoped_to_its_schema_with_a_transaction_even_for_single_writes(
        bool system, string expectedRole)
    {
        var configuration = Configuration();
        ModulePostgres.ValidateTargets(configuration);
        using var root = new ServiceCollection()
            .AddSellevateTenancy()
            .AddSellevateEventing(configuration)
            .AddModuleDbContext<ProbeContext>((provider, options) =>
                options.UseModulePostgres<ProbeContext>(provider, configuration))
            .BuildServiceProvider(validateScopes: true);
        using var scope = root.CreateScope();
        if (system)
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().EnterSystemMode();
        }

        var context = scope.ServiceProvider.GetRequiredService<ProbeContext>();
        var connection = new NpgsqlConnectionStringBuilder(context.Database.GetConnectionString());
        connection.Username.Should().Be(expectedRole);
        connection.SearchPath.Should().Be("pg_catalog");
        connection.MaxPoolSize.Should().Be(system ? 24 : 48);
        connection.Database.Should().Be("sellevate_monolith");
        connection.Timezone.Should().Be("UTC");
        context.Database.AutoTransactionBehavior.Should().Be(AutoTransactionBehavior.Always);
        var options = context.GetService<IDbContextOptions>();
        var relational = RelationalOptionsExtension.Extract(options);
        relational.MigrationsHistoryTableName.Should().Be("__EFMigrationsHistory");
        relational.MigrationsHistoryTableSchema.Should().Be(ProbeContext.Schema);
    }

    [Test]
    public void The_runtime_pool_is_shared_when_no_separate_system_role_is_configured()
    {
        var config = Configuration(runtime: Runtime + ";Maximum Pool Size=8", jobs: "");
        var connection = PostgresConnectionStrings.Workload(config, system: false);
        PostgresConnectionStrings.Workload(config, system: true).Should().Be(connection);
        new NpgsqlConnectionStringBuilder(connection).MaxPoolSize.Should().Be(8);

        config["Database:ApplicationPoolSize"] = "6";
        new NpgsqlConnectionStringBuilder(PostgresConnectionStrings.Workload(config, system: false))
            .MaxPoolSize.Should().Be(6);
        config["Database:ApplicationPoolSize"] = "0";
        FluentActions.Invoking(() => PostgresConnectionStrings.Workload(config, system: false))
            .Should().Throw<InvalidOperationException>();
    }

    [Test]
    public void Application_pool_size_can_exceed_the_driver_default_unless_the_dsn_sets_a_lower_ceiling()
    {
        var config = Configuration();
        config["Database:ApplicationPoolSize"] = "120";
        new NpgsqlConnectionStringBuilder(PostgresConnectionStrings.Workload(config, system: false))
            .MaxPoolSize.Should().Be(120);
        config["ConnectionStrings:Postgres"] = Runtime + ";MaxPoolSize=100";
        new NpgsqlConnectionStringBuilder(PostgresConnectionStrings.Workload(config, system: false))
            .MaxPoolSize.Should().Be(100);
        config["ConnectionStrings:Postgres"] = Runtime + ";MaxPoolSize=9;MinPoolSize=12";
        FluentActions.Invoking(() => PostgresConnectionStrings.Workload(config, system: false))
            .Should().Throw<InvalidOperationException>();
    }

    [Test]
    public void Historical_migrations_keep_the_module_search_path()
    {
        var options = new DbContextOptionsBuilder<ProbeContext>();
        options.UseModulePostgres<ProbeContext>(Ddl);
        using var context = new ProbeContext(options.Options);
        new NpgsqlConnectionStringBuilder(context.Database.GetConnectionString())
            .SearchPath.Should().Be(ProbeContext.Schema);
    }

    [Test]
    public void Allow_a_named_copy_using_the_transfer_tools_naming_rule()
    {
        var config = Configuration(runtime: "Host=postgres;Database=sellevate_monolith_rehearsal_22", jobs: "", ddl: "");
        ModulePostgres.ValidateTargets(config);
    }

    [Test]
    public void Optional_roles_do_not_produce_empty_connection_strings()
    {
        var config = Configuration(ddl: "", jobs: " ");
        ModulePostgres.ValidateTargets(config);
        PostgresConnectionStrings.SystemJobs(config).Should().Be(Runtime);
        PostgresConnectionStrings.Migrations(config).Should().Be(Runtime);
    }

    private static IConfiguration Configuration(string runtime = Runtime, string jobs = SystemRole, string ddl = Ddl)
        => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = runtime,
            ["ConnectionStrings:PostgresSystem"] = jobs,
            ["ConnectionStrings:PostgresMigrations"] = ddl,
        }).Build();

    private sealed class ProbeContext(DbContextOptions<ProbeContext> options) : DbContext(options), IModuleDbContext
    {
        public static string Schema => "probe";
    }
}
