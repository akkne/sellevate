using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using NSubstitute;
using NUnit.Framework;
using Sellevate.BuildingBlocks.DependencyInjection;
using Sellevate.BuildingBlocks.Eventing;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Gamification.Features.Gamification.Services.Abstract;
using Sellevate.Gamification.Infrastructure.Data;

namespace Sellevate.Gamification.Tests.Integration;

/// <summary>Disposable database. Every user operation runs as NOBYPASSRLS, never the migration role.</summary>
public abstract class GamificationPostgresFixture
{
    private readonly string _database = $"gamification_test_{Guid.NewGuid():N}";
    private readonly string _role = $"gamification_app_{Guid.NewGuid():N}";
    private readonly string _password = Guid.NewGuid().ToString("N");
    private bool _createdDatabase;
    private bool _createdRole;

    private static NpgsqlConnectionStringBuilder AdminOptions => new()
    {
        Host = Environment.GetEnvironmentVariable("TENANCY_RLS_TEST_POSTGRES_HOST") ?? "127.0.0.1",
        Port = int.Parse(Environment.GetEnvironmentVariable("LOCAL_POSTGRES_PORT") ?? "5433"),
        Username = Environment.GetEnvironmentVariable("TENANCY_RLS_TEST_POSTGRES_SUPERUSER") ?? "st",
        Password = Environment.GetEnvironmentVariable("TENANCY_RLS_TEST_POSTGRES_SUPERUSER_PASSWORD") ?? "st_secret",
        Database = "postgres",
        Timeout = 3,
        Pooling = false,
    };

    protected string OwnerConnection => new NpgsqlConnectionStringBuilder(AdminOptions.ConnectionString)
    {
        Database = _database,
    }.ConnectionString;

    private string RuntimeConnection => new NpgsqlConnectionStringBuilder(OwnerConnection)
    {
        Username = _role,
        Password = _password,
    }.ConnectionString;

    [OneTimeSetUp]
    public async Task CreateDatabaseAsync()
    {
        await using var admin = new NpgsqlConnection(AdminOptions.ConnectionString);
        try
        {
            await admin.OpenAsync();
        }
        catch (NpgsqlException) when (Environment.GetEnvironmentVariable("LOCAL_POSTGRES_PORT") is null)
        {
            Assert.Ignore("PostgreSQL unavailable. Set LOCAL_POSTGRES_PORT for the Gamification integration tests.");
        }

        await ExecuteAsync(admin, $"CREATE DATABASE {_database}");
        _createdDatabase = true;
        await ExecuteAsync(admin, $"CREATE ROLE {_role} LOGIN PASSWORD '{_password}' NOBYPASSRLS");
        _createdRole = true;

        var options = new DbContextOptionsBuilder<GamificationDbContext>();
        options.UseModulePostgres<GamificationDbContext>(OwnerConnection);
        await using var database = new GamificationDbContext(options.Options, new TenantContext());
        await database.Database.MigrateAsync();

        await using var owner = new NpgsqlConnection(OwnerConnection);
        await owner.OpenAsync();
        await ExecuteAsync(owner, $"""
            GRANT USAGE ON SCHEMA gamification TO {_role};
            GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA gamification TO {_role};
            """);
    }

    [OneTimeTearDown]
    public async Task RemoveDatabaseAsync()
    {
        if (!_createdDatabase && !_createdRole)
        {
            return;
        }

        await using var admin = new NpgsqlConnection(AdminOptions.ConnectionString);
        await admin.OpenAsync();
        if (_createdDatabase)
        {
            await ExecuteAsync(admin, $"DROP DATABASE {_database}");
        }
        if (_createdRole)
        {
            await ExecuteAsync(admin, $"DROP ROLE {_role}");
        }
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    protected ServiceProvider CreateProvider(bool runWorkers = false, params LocalEventHandler[] handlers)
        => CreateProvider(null, runWorkers, handlers);

    protected ServiceProvider CreateProvider(IStreakClock? clock, bool runWorkers, params LocalEventHandler[] handlers)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = RuntimeConnection,
            ["ConnectionStrings:PostgresSystem"] = OwnerConnection,
            ["ConnectionStrings:PostgresMigrations"] = OwnerConnection,
        }).Build();

        var services = new ServiceCollection();
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns("Integration");
        services.AddSingleton(environment);
        services.AddSellevateTenancy().AddSellevateEventing(config);
        services.AddGamificationModule(config, runWorkers);
        if (clock is not null)
        {
            services.AddSingleton(clock);
        }

        foreach (var handler in handlers)
        {
            services.AddSingleton(handler);
        }

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    protected static async Task PublishAsync<T>(
        IServiceProvider services, Guid organizationId, string type, T payload, bool platform = false)
    {
        await using var scope = services.CreateAsyncScope();
        var tenant = scope.ServiceProvider.GetRequiredService<TenantContext>();
        tenant.SetOrganization(organizationId);
        if (platform)
        {
            tenant.EnterPlatformMode();
        }
        await scope.ServiceProvider.GetRequiredService<IEventPublisher>()
            .PublishAsync(type, payload, organizationId: organizationId);
    }

    protected static async Task WithTenantAsync(
        IServiceProvider services, Guid organizationId, Func<GamificationDbContext, Task> action)
    {
        await using var scope = services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().SetOrganization(organizationId);
        var database = scope.ServiceProvider.GetRequiredService<GamificationDbContext>();
        await using var transaction = await database.Database.BeginTransactionAsync();
        await action(database);
        await transaction.CommitAsync();
    }
}
