using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Sellevate.BuildingBlocks.Tenancy;

namespace Sellevate.BuildingBlocks.Persistence;

/// <summary>Each relational module owns exactly one schema and one EF history in the shared database.</summary>
public interface IModuleDbContext
{
    static abstract string Schema { get; }
}

/// <summary>
/// Keeps design time, migrations, background work and HTTP requests on the same database.
/// EF models qualify all tables. A per-module search path also covers the historical migrations
/// whose original SQL predates the move from one public schema per database.
/// </summary>
public static partial class ModulePostgres
{
    public const string HistoryTable = "__EFMigrationsHistory";

    /// <summary>
    /// Same allowlist as the transfer CLI. Never run DDL on an arbitrary existing database, including
    /// legacy installations that used custom names.
    /// </summary>
    [GeneratedRegex(@"\Asellevate_monolith(?:_[a-z0-9_]{1,30})?\z", RegexOptions.CultureInvariant)]
    private static partial Regex TargetName();

    /// <summary>The EF tools use exactly the same schema and migration role as the host.</summary>
    public static DbContextOptions<TContext> DesignTimeOptions<TContext>() where TContext : DbContext, IModuleDbContext
    {
        var configuration = new ConfigurationBuilder().AddEnvironmentVariables().Build();
        if (string.IsNullOrWhiteSpace(configuration.GetConnectionString(PostgresConnectionNames.Runtime)))
        {
            configuration["ConnectionStrings:Postgres"] = configuration.GetConnectionString(PostgresConnectionNames.Migrations)
                is { Length: > 0 } ddl ? ddl : "Host=localhost;Database=sellevate_monolith;Username=postgres";
        }

        ValidateTargets(configuration);
        var options = new DbContextOptionsBuilder<TContext>();
        options.UseModulePostgres<TContext>(PostgresConnectionStrings.Migrations(configuration));
        return options.Options;
    }

    public static DbContextOptionsBuilder UseModulePostgres<TContext>(
        this DbContextOptionsBuilder options, IServiceProvider services, IConfiguration configuration)
        where TContext : DbContext, IModuleDbContext
    {
        var system = services.GetRequiredService<ITenantContext>().IsSystem;
        return options.UseNpgsql(PostgresConnectionStrings.Workload(configuration, system),
            postgres => postgres.MigrationsHistoryTable(HistoryTable, TContext.Schema));
    }

    /// <summary>For migrations and design-time use, including SQL written before schemas were separated.</summary>
    public static DbContextOptionsBuilder UseModulePostgres<TContext>(
        this DbContextOptionsBuilder options, string connectionString)
        where TContext : DbContext, IModuleDbContext
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString)
        {
            SearchPath = TContext.Schema,
            Timezone = "UTC",
        };
        return options.UseNpgsql(builder.ConnectionString,
            postgres => postgres.MigrationsHistoryTable(HistoryTable, TContext.Schema));
    }

    /// <summary>Reject accidental reuse of a legacy database or split DDL and application targets.</summary>
    public static void ValidateTargets(IConfiguration configuration)
    {
        var runtime = new NpgsqlConnectionStringBuilder(PostgresConnectionStrings.Runtime(configuration));
        if (string.IsNullOrWhiteSpace(runtime.Host)
            || !TargetName().IsMatch(runtime.Database ?? string.Empty))
        {
            throw new InvalidOperationException("The monolith requires a dedicated PostgreSQL database.");
        }

        foreach (var connection in new[]
                 {
                     PostgresConnectionStrings.Migrations(configuration),
                     PostgresConnectionStrings.SystemJobs(configuration),
                 })
        {
            var other = new NpgsqlConnectionStringBuilder(connection);
            if (runtime.Database != other.Database || runtime.Port != other.Port
                || !string.Equals(runtime.Host, other.Host, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Postgres, PostgresMigrations and PostgresSystem must target the same database.");
            }
        }
    }
}
