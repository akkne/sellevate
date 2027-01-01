using Microsoft.Extensions.Logging;
using Npgsql;

namespace Sellevate.BuildingBlocks.Persistence;

/// <summary>Creates the shared database only on explicit initial installation.</summary>
public static class DatabaseBootstrapper
{
    private const string MaintenanceDatabaseName = "postgres";

    private const string DatabaseExistsSql = "SELECT 1 FROM pg_database WHERE datname = @name";

    public static async Task EnsureDatabaseExistsAsync(
        string connectionString, ILogger logger, CancellationToken cancellationToken = default)
    {
        var connectionStringBuilder = new NpgsqlConnectionStringBuilder(connectionString);
        var targetDatabase = connectionStringBuilder.Database;

        if (string.IsNullOrWhiteSpace(targetDatabase))
        {
            throw new InvalidOperationException(
                $"ConnectionStrings:{PostgresConnectionNames.Runtime} must specify a Database.");
        }

        var maintenanceConnectionString = new NpgsqlConnectionStringBuilder(connectionString)
        {
            Database = MaintenanceDatabaseName,
        }.ConnectionString;

        await using var connection = new NpgsqlConnection(maintenanceConnectionString);
        await connection.OpenAsync(cancellationToken);

        await using (var existsCommand = connection.CreateCommand())
        {
            existsCommand.CommandText = DatabaseExistsSql;
            existsCommand.Parameters.AddWithValue("name", targetDatabase);
            var exists = await existsCommand.ExecuteScalarAsync(cancellationToken) is not null;
            if (exists)
            {
                return;
            }
        }

        await using var createCommand = connection.CreateCommand();
        createCommand.CommandText = $"CREATE DATABASE \"{targetDatabase.Replace("\"", "\"\"")}\"";
        try
        {
            await createCommand.ExecuteNonQueryAsync(cancellationToken);
            logger.LogInformation("Created database {Database}", targetDatabase);
        }
        catch (PostgresException postgresException)
            when (postgresException.SqlState == PostgresErrorCodes.DuplicateDatabase)
        {
            logger.LogInformation("Database {Database} already created concurrently; continuing", targetDatabase);
        }
    }
}
