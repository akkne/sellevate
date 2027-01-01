using Npgsql;
using Sellevate.BuildingBlocks.Persistence;

namespace Sellevate.Api;

/// <summary>
/// Run DDL separately from serving requests. All schemas are checked before changing the first one.
/// Seeding is opt-in and happens after every schema is ready for local event subscribers.
/// </summary>
internal sealed class ModuleDatabase(IReadOnlyList<ApiModules.Module> modules) : IMonolithActivation
{
    private readonly SqlModule[] _storage = modules.Select(module => module.Storage).OfType<SqlModule>().ToArray();
    private DateTime? _activated;

    public DateTime SinceUtc => _activated ?? throw new InvalidOperationException("The installation has not been verified.");

    /// <summary>
    /// Holds a session lock across seven independent migration transactions. Only a verified empty
    /// database can start a bootstrap.
    /// </summary>
    public async Task InitializeAsync(WebApplication app)
    {
        var config = app.Configuration;
        var token = app.Lifetime.ApplicationStopping;
        var allowCreate = config.GetValue<bool>("Database:AllowCreate");
        var seed = config.GetValue<bool>("Database:Seed");
        if (seed && !allowCreate)
        {
            throw new InvalidOperationException("Initial seed requires an explicit new installation.");
        }

        if (!app.Environment.IsEnvironment("Testing"))
        {
            ModulePostgres.ValidateTargets(config);
        }

        var ddl = PostgresConnectionStrings.Migrations(config);
        if (allowCreate && DatabaseMigrator.HasTransferTarget(config))
        {
            throw new InvalidOperationException("A verified transfer must not create or seed a database.");
        }

        if (allowCreate)
        {
            await DatabaseBootstrapper.EnsureDatabaseExistsAsync(ddl, app.Logger, token);
        }

        await using var connection = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(ddl) { Pooling = false }.ConnectionString);
        await connection.OpenAsync(token);
        await using var command = new NpgsqlCommand(
            "SELECT pg_try_advisory_lock(hashtext('sellevate.api'), hashtext(current_database()))", connection);
        if (await command.ExecuteScalarAsync(token) is not true)
        {
            throw new InvalidOperationException("Another process is already migrating this installation.");
        }

        var transferRequired = false;
        foreach (var storage in _storage)
        {
            transferRequired |= await storage.ValidateBeforeMigrationAsync(connection, allowCreate, token);
        }

        var trackSeed = allowCreate && _storage.Any(module => module.Schema == "learning");
        var empty = trackSeed && await IsEmptyAsync(connection, token);
        if (trackSeed && !empty && seed)
        {
            seed = await SeedRequiredAsync(connection, token);
        }

        if (transferRequired && !DatabaseMigrator.HasTransferTarget(config))
        {
            throw new InvalidOperationException(
                "A verified transfer is required. Run prepare-monolith-access.sh --migrate --from-transfer RUN.");
        }

        await DatabaseMigrator.VerifyTransferTargetAsync(connection, config, token);
        foreach (var storage in _storage)
        {
            await using var scope = app.Services.CreateAsyncScope();
            app.Logger.LogInformation("Applying migrations for {Schema}", storage.Schema);
            await storage.Apply(scope.ServiceProvider, config, app.Logger, token);
        }

        await CheckHistoriesAsync(connection, servingRequests: false, token);
        if (empty)
        {
            await AdvanceSeedAsync(connection, "imported", "pending", token);
        }

        if (seed)
        {
            foreach (var module in modules)
            {
                if (module.Seed is not null)
                {
                    await module.Seed(app);
                }
            }

            if (trackSeed)
            {
                await AdvanceSeedAsync(connection, "pending", "complete", token);
            }
        }

        app.Logger.LogInformation("Database is current for {Count} SQL modules", _storage.Length);
    }

    private static async Task<bool> IsEmptyAsync(NpgsqlConnection connection, CancellationToken token)
    {
        await using var command = new NpgsqlCommand("""
            SELECT NOT EXISTS (
                SELECT FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
                WHERE n.nspname !~ '^pg_' AND n.nspname <> 'information_schema'
                AND c.relkind IN ('r', 'p', 'f', 'S', 'm', 'v'))
            """, connection);
        return await command.ExecuteScalarAsync(token) is true;
    }

    private static async Task<bool> SeedRequiredAsync(NpgsqlConnection connection, CancellationToken token)
    {
        await using var exists = new NpgsqlCommand(
            """SELECT to_regclass('learning."__MonolithActivation"') IS NOT NULL""", connection);
        if (await exists.ExecuteScalarAsync(token) is true)
        {
            await using var command = new NpgsqlCommand(
                """SELECT "SeedState" FROM learning."__MonolithActivation" WHERE "Id" = 1""", connection);
            var state = await command.ExecuteScalarAsync(token);
            if (state is "pending" or "complete")
            {
                return state is "pending";
            }
        }

        throw new InvalidOperationException("Refusing to seed a transferred or unrecognized database.");
    }

    private static async Task AdvanceSeedAsync(
        NpgsqlConnection connection, string previous, string next, CancellationToken token)
    {
        await using var command = new NpgsqlCommand("""
            UPDATE learning."__MonolithActivation" SET "SeedState" = @next
            WHERE "Id" = 1 AND "SeedState" = @previous
            """, connection);
        command.Parameters.AddWithValue("next", next);
        command.Parameters.AddWithValue("previous", previous);
        if (await command.ExecuteNonQueryAsync(token) != 1)
        {
            throw new InvalidOperationException("Unexpected bootstrap state. Check the database before continuing.");
        }
    }

    public async Task CheckAsync(IConfiguration configuration, CancellationToken token)
    {
        ModulePostgres.ValidateTargets(configuration);
        await using var connection = new NpgsqlConnection(PostgresConnectionStrings.Workload(configuration, system: false));
        await connection.OpenAsync(token);
        if (configuration.GetValue<bool>("Database:RequireRestrictedRole"))
        {
            await CheckRoleAsync(connection, system: false, token);
            await using var jobs = new NpgsqlConnection(PostgresConnectionStrings.Workload(configuration, system: true));
            await jobs.OpenAsync(token);
            await CheckRoleAsync(jobs, system: true, token);
        }

        await CheckHistoriesAsync(connection, servingRequests: true, token);
    }

    /// <summary>
    /// Both roles are installation-specific. Neither may administer the cluster, own a module schema,
    /// create objects there, or edit EF history. Only jobs may bypass row-level security.
    /// </summary>
    private async Task CheckRoleAsync(NpgsqlConnection connection, bool system, CancellationToken token)
    {
        await using var command = new NpgsqlCommand("""
            WITH relations AS (
                SELECT c.oid, c.relowner, c.relrowsecurity, c.relforcerowsecurity, n.nspname || '.' || c.relname AS name
                FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
                WHERE n.nspname = ANY(@schemas) AND c.relkind IN ('r', 'p', 'f', 'm', 'v')
            )
            SELECT NOT (rolsuper OR rolcreaterole OR rolcreatedb OR rolreplication)
                AND rolbypassrls = @system
                AND NOT EXISTS (SELECT FROM pg_auth_members WHERE member = r.oid)
                AND NOT has_database_privilege(current_database(), 'CREATE')
                AND EXISTS (SELECT FROM pg_namespace n WHERE n.nspname = 'hangfire'
                    AND has_schema_privilege(n.oid, 'USAGE') = @system
                    AND has_schema_privilege(n.oid, 'CREATE') = @system)
                AND NOT EXISTS (
                    SELECT FROM pg_namespace n WHERE n.nspname = ANY(@schemas)
                    AND (has_schema_privilege(n.oid, 'CREATE') OR NOT has_schema_privilege(n.oid, 'USAGE')))
                AND (SELECT count(*) FROM relations WHERE name = ANY(@tables)) = cardinality(@tables)
                AND NOT EXISTS (
                    SELECT FROM relations c
                    WHERE pg_has_role(c.relowner, 'MEMBER')
                        OR has_table_privilege(c.oid, 'TRUNCATE, REFERENCES, TRIGGER')
                        OR (name = ANY(@protected) AND (NOT relrowsecurity OR NOT relforcerowsecurity
                            OR NOT EXISTS (SELECT FROM pg_policy WHERE polrelid = c.oid)))
                        OR CASE
                            WHEN name = ANY(@tables) THEN
                                NOT (has_table_privilege(c.oid, 'SELECT') AND has_table_privilege(c.oid, 'INSERT')
                                    AND has_table_privilege(c.oid, 'UPDATE') AND has_table_privilege(c.oid, 'DELETE'))
                            WHEN name = ANY(@metadata) THEN
                                NOT has_table_privilege(c.oid, 'SELECT') OR has_table_privilege(c.oid, 'DELETE')
                                    OR has_any_column_privilege(c.oid, 'INSERT, UPDATE, REFERENCES')
                            ELSE has_table_privilege(c.oid, 'DELETE')
                                OR has_any_column_privilege(c.oid, 'SELECT, INSERT, UPDATE, REFERENCES')
                        END)
            FROM pg_roles r WHERE rolname = current_user
            """, connection);
        command.Parameters.AddWithValue("system", system);
        command.Parameters.AddWithValue("schemas", _storage.Select(module => module.Schema).ToArray());
        command.Parameters.AddWithValue("tables", _storage
            .SelectMany(module => module.Tables.Select(table => $"{module.Schema}.{table}")).ToArray());
        command.Parameters.AddWithValue("protected", _storage
            .SelectMany(module => module.ProtectedTables.Select(table => $"{module.Schema}.{table}")).ToArray());
        command.Parameters.AddWithValue("metadata", _storage.Select(module => $"{module.Schema}.{ModulePostgres.HistoryTable}")
            .Append("learning.__MonolithActivation").ToArray());
        if (await command.ExecuteScalarAsync(token) is not true)
        {
            var role = system ? "PostgresSystem" : "Postgres";
            throw new InvalidOperationException($"Unexpected permissions for {role}. Check monolith grants and RLS roles.");
        }
    }

    private async Task CheckHistoriesAsync(NpgsqlConnection connection, bool servingRequests, CancellationToken token)
    {
        if (_storage.Length == 0)
        {
            return;
        }

        if (_storage.Any(module => module.Schema == "learning"))
        {
            await using var activation = new NpgsqlCommand(
                """SELECT "SinceUtc", "SeedState" FROM learning."__MonolithActivation" WHERE "Id" = 1""", connection);
            await using var metadata = await activation.ExecuteReaderAsync(token);
            if (!await metadata.ReadAsync(token) || metadata.GetValue(0) is not DateTime since
                || since.Kind != DateTimeKind.Utc || (_activated is not null && _activated != since))
            {
                throw new InvalidOperationException("Missing or unexpected activation time. Verify the database migration.");
            }

            if (servingRequests && metadata.GetString(1) is not ("complete" or "imported"))
            {
                throw new InvalidOperationException("Initial seed is incomplete. Finish initializing the new installation before serving requests.");
            }

            _activated ??= since;
        }

        var query = string.Join(" UNION ALL ", _storage.Select(module => module.StatusQuery));
        await using var command = new NpgsqlCommand(query, connection);
        await using var reader = await command.ExecuteReaderAsync(token);
        var remaining = _storage.ToDictionary(module => module.Schema);
        while (await reader.ReadAsync(token))
        {
            var name = reader.GetString(0);
            remaining[name].Validate(reader.GetFieldValue<string[]>(1), reader.GetBoolean(2),
                migrating: false, allowCreate: false);
            remaining.Remove(name);
        }

        if (remaining.Count != 0)
        {
            throw new InvalidOperationException("Incomplete PostgreSQL schema verification.");
        }
    }
}
