using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NSubstitute;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Contracts.Identity;
using Sellevate.BuildingBlocks.DependencyInjection;
using Sellevate.BuildingBlocks.Email.Abstract;
using Sellevate.BuildingBlocks.Messaging;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Organization.Infrastructure.Data;

namespace Sellevate.Organization.Tests.Integration;

/// <summary>Disposable database. DDL and requests use separate roles to exercise real RLS policies.</summary>
public abstract class OrganizationPostgresFixture
{
    private readonly string _name = $"org_test_{Guid.NewGuid():N}";
    private readonly string _role = $"org_user_{Guid.NewGuid():N}";
    private readonly string _password = Guid.NewGuid().ToString("N");
    private string? _pooledRuntime;
    private bool _createdDatabase;
    private bool _createdRole;

    protected static readonly Guid Actor = Guid.NewGuid();

    private static NpgsqlConnectionStringBuilder Admin => new()
    {
        Host = Environment.GetEnvironmentVariable("TENANCY_RLS_TEST_POSTGRES_HOST") ?? "127.0.0.1",
        Port = int.Parse(Environment.GetEnvironmentVariable("LOCAL_POSTGRES_PORT") ?? "5433"),
        Username = Environment.GetEnvironmentVariable("TENANCY_RLS_TEST_POSTGRES_SUPERUSER") ?? "st",
        Password = Environment.GetEnvironmentVariable("TENANCY_RLS_TEST_POSTGRES_SUPERUSER_PASSWORD") ?? "st_secret",
        Database = "postgres",
        Timeout = 3,
        Pooling = false,
    };

    private string Owner => new NpgsqlConnectionStringBuilder(Admin.ConnectionString) { Database = _name }.ConnectionString;

    [OneTimeSetUp]
    public async Task SetUpPostgresAsync()
    {
        await using var admin = new NpgsqlConnection(Admin.ConnectionString);
        try
        {
            await admin.OpenAsync();
        }
        catch (NpgsqlException) when (Environment.GetEnvironmentVariable("LOCAL_POSTGRES_PORT") is null)
        {
            Assert.Ignore("PostgreSQL is unavailable. Set LOCAL_POSTGRES_PORT to run the Organization integration tests.");
        }

        await ExecuteAsync(admin, $"CREATE DATABASE {_name}");
        _createdDatabase = true;
        await ExecuteAsync(admin, $"CREATE ROLE {_role} LOGIN PASSWORD '{_password}' NOSUPERUSER NOBYPASSRLS");
        _createdRole = true;

        var options = new DbContextOptionsBuilder<OrganizationDbContext>();
        options.UseModulePostgres<OrganizationDbContext>(Owner);
        await using var database = new OrganizationDbContext(options.Options, new TenantContext());
        await database.Database.MigrateAsync();

        await using var owner = new NpgsqlConnection(Owner);
        await owner.OpenAsync();
        await ExecuteAsync(owner, $"""
            GRANT USAGE ON SCHEMA organization TO {_role};
            GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA organization TO {_role};
            REVOKE USAGE ON SCHEMA public FROM PUBLIC;
            """);
    }

    [OneTimeTearDown]
    public async Task TearDownPostgresAsync()
    {
        if (!_createdRole && !_createdDatabase)
        {
            return;
        }

        if (_pooledRuntime is not null)
        {
            await using var pool = new NpgsqlConnection(_pooledRuntime);
            NpgsqlConnection.ClearPool(pool);
        }

        await using var admin = new NpgsqlConnection(Admin.ConnectionString);
        await admin.OpenAsync();
        if (_createdDatabase)
        {
            await ExecuteAsync(admin, $"DROP DATABASE {_name}");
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

    protected async Task WaitForContendedAdvisoryLockAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await using var connection = new NpgsqlConnection(Owner);
        await connection.OpenAsync(timeout.Token);
        await using var command = new NpgsqlCommand("""
            SELECT EXISTS (
                SELECT 1 FROM pg_locks
                WHERE database = (SELECT oid FROM pg_database WHERE datname = current_database())
                  AND locktype = 'advisory'
                GROUP BY classid, objid, objsubid
                HAVING bool_or(granted) AND bool_or(NOT granted)
            )
            """, connection);
        while (await command.ExecuteScalarAsync(timeout.Token) is not true)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(10), timeout.Token);
        }
    }

    protected ServiceProvider CreateProvider(
        IIdentityBootstrap? identity = null, LocalEventHandler? handler = null, IEmailSender? sender = null,
        bool singleConnectionPool = false)
    {
        var runtime = new NpgsqlConnectionStringBuilder(Owner)
        {
            Username = _role,
            Password = null,
            Pooling = singleConnectionPool,
        };
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = runtime.ConnectionString,
            ["ConnectionStrings:PostgresPassword"] = _password,
            ["Database:ApplicationPoolSize"] = "1",
            ["ConnectionStrings:PostgresSystem"] = Owner,
            ["ConnectionStrings:PostgresMigrations"] = Owner,
        }).Build();

        if (singleConnectionPool)
        {
            _pooledRuntime = PostgresConnectionStrings.Workload(config, system: false);
        }

        var services = new ServiceCollection();
        services.AddRouting().AddAuthorization(AuthorizationPolicies.Register);
        services.AddScoped<IHttpContextAccessor, Request>();
        services.AddSellevateTenancy().AddSellevateEventing(config).AddSellevateEmail(config);
        services.AddSingleton(identity ?? Substitute.For<IIdentityBootstrap>());
        services.AddSingleton(sender ?? Substitute.For<IEmailSender>());
        services.AddOrganizationModule(config, runWorkers: false);
        if (handler is not null)
        {
            services.AddSingleton(handler);
        }

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    protected static AsyncServiceScope RequestScope(
        IServiceProvider provider,
        string platformRole = "SuperAdmin",
        Guid? organizationId = null,
        string? organizationRole = null)
    {
        var scope = provider.CreateAsyncScope();
        var tenant = scope.ServiceProvider.GetRequiredService<TenantContext>();
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, Actor.ToString()),
            new(ClaimTypes.Role, platformRole),
        };
        if (organizationId is { } id)
        {
            tenant.SetOrganization(id);
            claims.Add(new Claim("org_id", id.ToString()));
        }

        if (organizationRole is not null)
        {
            claims.Add(new Claim("org_role", organizationRole));
        }

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "Integration"));
        if (PlatformRoles.IsPlatformStaff(principal))
        {
            tenant.EnterPlatformMode();
        }

        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext =
            new DefaultHttpContext { User = principal };
        return scope;
    }

    private sealed class Request : IHttpContextAccessor
    {
        public HttpContext? HttpContext { get; set; }
    }
}
