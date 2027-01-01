using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Sellevate.BuildingBlocks.Persistence;

/// <summary>
/// Applies a module's migrations on a DDL connection without request interceptors.
/// The host has already opened and checked the target database. Never create it implicitly here.
/// </summary>
public static class DatabaseMigrator
{
    private const string TransferSystem = "Database:TransferSystemId";
    private const string TransferOid = "Database:TransferDatabaseOid";

    public static bool HasTransferTarget(IConfiguration configuration)
        => configuration[TransferSystem] is not null || configuration[TransferOid] is not null;

    /// <summary>
    /// The transfer tool binds the first DDL to the checked cluster and database. Verify both on
    /// the session holding the lock and on each physical connection that will apply migrations.
    /// </summary>
    public static async Task VerifyTransferTargetAsync(
        NpgsqlConnection connection, IConfiguration configuration, CancellationToken cancellationToken)
    {
        if (!HasTransferTarget(configuration))
        {
            return;
        }

        await using var verify = new NpgsqlCommand("""
            SELECT d.oid::text = @oid AND (pg_catalog.pg_control_system()).system_identifier::text = @system
                AND pg_catalog.pg_get_userbyid(d.datdba) = current_user
                AND NOT EXISTS (
                    SELECT FROM pg_catalog.aclexplode(coalesce(d.datacl, pg_catalog.acldefault('d', d.datdba))) a
                    WHERE a.grantee <> d.datdba AND a.privilege_type = 'CONNECT')
            FROM pg_catalog.pg_database d WHERE d.datname = pg_catalog.current_database()
            """, connection);
        verify.Parameters.AddWithValue("oid", configuration[TransferOid] ?? string.Empty);
        verify.Parameters.AddWithValue("system", configuration[TransferSystem] ?? string.Empty);
        if (await verify.ExecuteScalarAsync(cancellationToken) is not true)
        {
            throw new InvalidOperationException("The migration connection does not match the verified transfer target or its access.");
        }
    }

    public static async Task MigrateAsync<TContext>(
        IServiceProvider services,
        IConfiguration configuration,
        ILogger logger,
        CancellationToken cancellationToken = default)
        where TContext : DbContext, IModuleDbContext
    {
        var connection = PostgresConnectionStrings.Migrations(configuration);
        logger.LogInformation("Applying {Schema} migrations to {Target}",
            TContext.Schema, PostgresConnectionStrings.Describe(connection));

        var options = new DbContextOptionsBuilder<TContext>();
        options.UseModulePostgres<TContext>(connection);
        await using var context = ActivatorUtilities.CreateInstance<TContext>(services, options.Options);
        await context.Database.OpenConnectionAsync(cancellationToken);
        await VerifyTransferTargetAsync((NpgsqlConnection)context.Database.GetDbConnection(), configuration, cancellationToken);
        await context.Database.MigrateAsync(cancellationToken);
    }
}
