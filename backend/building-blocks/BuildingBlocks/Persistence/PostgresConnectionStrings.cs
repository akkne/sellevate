using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Sellevate.BuildingBlocks.Persistence;

/// <summary>Resolves request, system and DDL roles for one PostgreSQL database.</summary>
public static class PostgresConnectionStrings
{
    public static string Runtime(IConfiguration configuration)
        => Required(configuration, PostgresConnectionNames.Runtime);

    public static string SystemJobs(IConfiguration configuration)
        => !string.IsNullOrWhiteSpace(configuration.GetConnectionString(PostgresConnectionNames.SystemJobs))
            ? Required(configuration, PostgresConnectionNames.SystemJobs)
            : Runtime(configuration);

    public static string Migrations(IConfiguration configuration)
        => IsSplitConfigured(configuration)
            ? Required(configuration, PostgresConnectionNames.Migrations)
            : Runtime(configuration);

    public static bool IsSplitConfigured(IConfiguration configuration)
        => !string.IsNullOrWhiteSpace(configuration.GetConnectionString(PostgresConnectionNames.Migrations));

    /// <summary>
    /// Every module, probe and event handler uses the same connection string for a given role.
    /// Distinct module search paths would silently multiply the configured pool limit by seven.
    /// Runtime queries qualify their tables. Historical DDL has its own schema-specific connection.
    /// </summary>
    public static string Workload(IConfiguration configuration, bool system)
    {
        var jobs = system && !string.IsNullOrWhiteSpace(configuration.GetConnectionString(PostgresConnectionNames.SystemJobs));
        var builder = new NpgsqlConnectionStringBuilder(jobs ? SystemJobs(configuration) : Runtime(configuration))
        {
            SearchPath = "pg_catalog",
            Timezone = "UTC",
        };
        var limit = jobs
            ? configuration.GetValue("Database:SystemPoolSize", 24)
            : configuration.GetValue("Database:ApplicationPoolSize", 48);
        if (builder.ShouldSerialize("Maximum Pool Size"))
        {
            limit = Math.Min(limit, builder.MaxPoolSize);
        }

        if (limit <= 0 || builder.MinPoolSize > limit)
        {
            throw new InvalidOperationException("Set a positive PostgreSQL pool size at least as large as the minimum.");
        }

        builder.MaxPoolSize = limit;
        return builder.ConnectionString;
    }

    /// <summary>
    /// Compose supplies secrets separately. Treat even quotes and semicolons as password characters, and
    /// never inject a password from one role into another role's DSN.
    /// </summary>
    private static string Required(IConfiguration configuration, string name)
    {
        var connection = configuration.GetConnectionString(name);
        if (string.IsNullOrWhiteSpace(connection))
        {
            throw new InvalidOperationException($"ConnectionStrings:{name} is not configured.");
        }

        return configuration.GetConnectionString(name + "Password") is { Length: > 0 } password
            ? new NpgsqlConnectionStringBuilder(connection) { Password = password }.ConnectionString
            : connection;
    }

    /// <summary>Host, database and username only, for the migration log.</summary>
    public static string Describe(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        return $"{builder.Host}:{builder.Port}/{builder.Database} as {builder.Username}";
    }
}
