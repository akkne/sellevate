using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Sellevate.BuildingBlocks.Persistence;

namespace Sellevate.Api;

/// <summary>One immutable EF history per module, including the original migration identifiers.</summary>
internal sealed record SqlModule(
    string Schema,
    string[] Migrations,
    string[] Tables,
    string[] ProtectedTables,
    Func<IServiceProvider, IConfiguration, ILogger, CancellationToken, Task> Apply)
{
    internal static SqlModule For<TContext>() where TContext : DbContext, IModuleDbContext
    {
        var types = typeof(TContext).Assembly.DefinedTypes
            .Where(type => !type.IsAbstract
                && type.GetCustomAttribute<DbContextAttribute>()?.ContextType == typeof(TContext)).ToArray();
        var ids = types.Where(type => typeof(Migration).IsAssignableFrom(type))
            .Select(type => type.GetCustomAttribute<MigrationAttribute>()!.Id)
            .Order(StringComparer.Ordinal)
            .ToArray();

        var snapshot = types.Single(type => typeof(ModelSnapshot).IsAssignableFrom(type));
        var model = ((ModelSnapshot)Activator.CreateInstance(snapshot)!).Model;
        var entities = model.GetEntityTypes().Where(entity => entity.GetTableName() is not null).ToArray();
        if (entities.Length == 0 || entities.Any(entity => entity.GetSchema() != TContext.Schema))
        {
            throw new InvalidOperationException($"Unexpected EF model schema for {TContext.Schema}.");
        }

        var tables = entities.Select(entity => entity.GetTableName()!).Distinct().ToArray();
        var protectedTables = entities.Where(entity => entity.FindProperty("OrganizationId") is not null)
            .Select(entity => entity.GetTableName()!)
            .Where(table => !IsGlobalDirectory(TContext.Schema, table))
            .Distinct().ToArray();

        return new SqlModule(TContext.Schema, ids, tables, protectedTables,
            (services, configuration, logger, token) =>
                DatabaseMigrator.MigrateAsync<TContext>(services, configuration, logger, cancellationToken: token));
    }

    /// <summary>
    /// Platform directories resolve membership before a tenant exists. For other tables OrganizationId
    /// implies enforced RLS, including nullable global content.
    /// </summary>
    private static bool IsGlobalDirectory(string schema, string table)
        => (schema, table) is ("organization", "DemoRequests")
            or ("identity", "ImpersonationAuditEntries" or "Memberships" or "OrganizationAuthConfigurations" or "OrganizationReplicas");

    /// <summary>
    /// The history schema comes solely from the compiled model.
    /// </summary>
    private string History => $"\"{Schema}\".\"{ModulePostgres.HistoryTable}\"";

    internal string StatusQuery =>
        $"""SELECT '{Schema}', ARRAY(SELECT "MigrationId" FROM {History} ORDER BY "MigrationId" COLLATE "C"), to_regclass('{Schema}."OutboxMessages"') IS NOT NULL""";

    /// <summary>Returns true for an original service history whose module migration is still pending.</summary>
    public async Task<bool> ValidateBeforeMigrationAsync(NpgsqlConnection connection, bool allowCreate, CancellationToken token)
    {
        await using var exists = new NpgsqlCommand($"SELECT to_regclass('{History}') IS NOT NULL", connection);
        if (await exists.ExecuteScalarAsync(token) is not true)
        {
            if (!allowCreate)
            {
                throw new InvalidOperationException($"Missing {History}. Verify the database transfer before starting migrations.");
            }

            return false;
        }

        await using var command = new NpgsqlCommand(StatusQuery, connection);
        await using var reader = await command.ExecuteReaderAsync(token);
        await reader.ReadAsync(token);
        var applied = reader.GetFieldValue<string[]>(1);
        Validate(applied, reader.GetBoolean(2), migrating: true, allowCreate);
        return applied.Length == ModuleMigrationIndex;
    }

    private int ModuleMigrationIndex => Array.FindIndex(Migrations, id => id.EndsWith("_ModuleSchema", StringComparison.Ordinal));

    public void Validate(string[] applied, bool hasLegacyQueue, bool migrating, bool allowCreate)
    {
        var baseline = ModuleMigrationIndex;
        var minimum = !migrating ? Migrations.Length : allowCreate ? 0 : baseline;
        if (baseline <= 0 || applied.Length < minimum || applied.Length > Migrations.Length
            || !applied.SequenceEqual(Migrations.Take(applied.Length), StringComparer.Ordinal)
            || (hasLegacyQueue && (!migrating || !allowCreate || applied.Length > baseline)))
        {
            throw new InvalidOperationException(
                $"Incompatible {Schema} schema or EF history. Check the target database and pending migrations.");
        }
    }
}
