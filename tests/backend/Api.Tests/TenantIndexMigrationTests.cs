using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using Npgsql;
using NUnit.Framework;

namespace Sellevate.Api.Tests;

/// <summary>Exercise the actual EF migrations and PostgreSQL catalog, in a unique local database per test.</summary>
[TestFixture]
public sealed class TenantIndexMigrationTests
{
    [TestCase(false)]
    [TestCase(true)]
    public async Task Current_indexes_match_the_model_and_allow_a_second_organization(bool import)
    {
        var settings = new NpgsqlConnectionStringBuilder
        {
            Host = "127.0.0.1",
            Port = int.Parse(Environment.GetEnvironmentVariable("LOCAL_POSTGRES_PORT") ?? "5433"),
            Username = Environment.GetEnvironmentVariable("TENANCY_RLS_TEST_POSTGRES_SUPERUSER") ?? "st",
            Password = Environment.GetEnvironmentVariable("TENANCY_RLS_TEST_POSTGRES_SUPERUSER_PASSWORD") ?? "st_secret",
            Database = "postgres",
            Pooling = false,
            Timeout = 3,
        };
        await using var admin = new NpgsqlConnection(settings.ConnectionString);
        try
        {
            await admin.OpenAsync();
        }
        catch (NpgsqlException) when (Environment.GetEnvironmentVariable("CI") is null
            && Environment.GetEnvironmentVariable("LOCAL_POSTGRES_PORT") is null)
        {
            Assert.Ignore("Local test PostgreSQL is not running.");
        }

        var database = $"sellevate_monolith_tenancy_{Guid.NewGuid().ToString("N")[..16]}";
        await RunAsync(admin, $"CREATE DATABASE {database} TEMPLATE template0");
        try
        {
            settings.Database = database;
            await using var target = new NpgsqlConnection(settings.ConnectionString);
            await target.OpenAsync();
            foreach (var module in ApiModules.Select(null).Where(module => module.Storage is not null))
            {
                var storage = module.Storage!;
                var type = module.Assembly.DefinedTypes.Single(type =>
                    typeof(IDesignTimeDbContextFactory<DbContext>).IsAssignableFrom(type) && !type.IsAbstract);
                var factory = (IDesignTimeDbContextFactory<DbContext>)Activator.CreateInstance(type)!;
                await using var context = factory.CreateDbContext([]);
                settings.SearchPath = storage.Schema;
                context.Database.SetConnectionString(settings.ConnectionString);
                if (import)
                {
                    var baseline = Array.FindIndex(storage.Migrations, id => id.EndsWith("_ModuleSchema", StringComparison.Ordinal));
                    await context.Database.MigrateAsync(storage.Migrations[baseline - 1]);
                    if (storage.Schema == "learning")
                    {
                        await CheckIncompleteRolloutAsync(context, target);
                    }
                }

                await context.Database.MigrateAsync();
                (await context.Database.GetAppliedMigrationsAsync()).Should().Equal(storage.Migrations);
                await CheckIndexesAsync(context, target, storage.Schema);
            }

            await CheckUniquenessAndIsolationAsync(target, import);
            await CheckActivationAsync(target, settings.ConnectionString);
        }
        finally
        {
            await RunAsync(admin, $"DROP DATABASE {database}");
        }
    }

    private static async Task CheckActivationAsync(NpgsqlConnection target, string connectionString)
    {
        var config = new ConfigurationManager();
        config["ConnectionStrings:Postgres"] = connectionString;
        var database = new ModuleDatabase(ApiModules.Select(null));
        await database.CheckAsync(config, CancellationToken.None);
        await RunAsync(target, """UPDATE learning."__MonolithActivation" SET "SeedState" = 'pending'""");
        await FluentActions.Awaiting(() => database.CheckAsync(config, CancellationToken.None))
            .Should().ThrowAsync<InvalidOperationException>().WithMessage("*seed is incomplete*");
        await RunAsync(target, """UPDATE learning."__MonolithActivation" SET "SeedState" = 'complete'""");
        await database.CheckAsync(config, CancellationToken.None);
    }

    private static async Task CheckIncompleteRolloutAsync(DbContext context, NpgsqlConnection connection)
    {
        await RunAsync(connection, """
            INSERT INTO learning."Skills" ("Id","OrganizationId","IconicName","OrderInTree","Title")
                VALUES (gen_random_uuid(),'11111111-1111-1111-1111-111111111111','test-key',1,'Before');
            CREATE INDEX "custom_keep_title" ON learning."Skills" ("Title");
            """);
        await RunAsync(connection, """
            CREATE INDEX CONCURRENTLY "IX_Skills_OrganizationId_Stage"
                ON learning."Skills" ("OrganizationId", "Stage")
            """);
        await RunAsync(connection, """
            CREATE UNIQUE INDEX "IX_Skills_OrganizationId_IconicName"
                ON learning."Skills" ("IconicName", "OrganizationId")
            """);
        await ExpectRejectionAsync(context, connection, "IX_Skills_OrganizationId_IconicName");
        await RunAsync(connection, """
            DROP INDEX learning."IX_Skills_OrganizationId_IconicName";
            ALTER INDEX learning."IX_Skills_IconicName" RENAME TO "custom_original";
            CREATE INDEX "IX_Skills_IconicName" ON learning."Skills" ("Stage");
            """);
        await ExpectRejectionAsync(context, connection, "IX_Skills_IconicName");
        await RunAsync(connection, """
            DROP INDEX learning."IX_Skills_IconicName";
            ALTER INDEX learning."custom_original" RENAME TO "IX_Skills_IconicName";
            """);
    }

    private static async Task ExpectRejectionAsync(DbContext context, NpgsqlConnection connection, string index)
    {
        var error = Assert.ThrowsAsync<PostgresException>(() => context.Database.MigrateAsync());
        error!.MessageText.Should().Contain("Unexpected or invalid index learning." + index);
        (await ReadAsync(connection, """
            SELECT to_regclass('learning."IX_Skills_IconicName"') IS NOT NULL
                AND to_regclass('learning."IX_Skills_IconicName_Global"') IS NULL
                AND EXISTS (SELECT FROM learning."Skills" WHERE "Title" = 'Before')
                AND NOT EXISTS (SELECT FROM learning."__EFMigrationsHistory" WHERE "MigrationId" LIKE '%ModuleSchema')
            """)).Should().Be(true);
    }

    private static async Task CheckIndexesAsync(DbContext context, NpgsqlConnection connection, string schema)
    {
        var expected = $"expected_{schema}";
        var create = context.Database.GenerateCreateScript()
            .Replace($"'{schema}'", $"'{expected}'")
            .Replace($"CREATE SCHEMA {schema};", $"CREATE SCHEMA {expected};")
            .Replace($"{schema}.", $"{expected}.");
        await RunAsync(connection, create);
        var mismatch = await ReadAsync(connection, $"""
            SELECT string_agg(e.indexname, ', ')
            FROM pg_indexes e
            LEFT JOIN pg_indexes a ON a.schemaname = '{schema}' AND e.indexname = a.indexname
            WHERE e.schemaname = '{expected}' AND e.indexname NOT LIKE 'PK\_%'
                AND replace(e.indexdef, ' ON {expected}.', ' ON {schema}.') IS DISTINCT FROM a.indexdef
            """);
        mismatch.Should().Be(DBNull.Value, $"every {schema} index should match the EF model");
    }

    private static async Task CheckUniquenessAndIsolationAsync(NpgsqlConnection target, bool import)
    {
        if (import)
        {
            (await ReadAsync(target, """
                SELECT to_regclass('learning.custom_keep_title') IS NOT NULL
                    AND EXISTS (SELECT FROM learning."Skills" WHERE "Title" = 'Before')
                """)).Should().Be(true);
        }
        else
        {
            await RunAsync(target, """
                INSERT INTO learning."Skills" ("Id","OrganizationId","IconicName","OrderInTree","Title")
                    VALUES (gen_random_uuid(),'11111111-1111-1111-1111-111111111111','test-key',1,'Before')
                """);
        }

        await using var transaction = await target.BeginTransactionAsync();
        var role = $"tenant_test_{Guid.NewGuid():N}";
        await RunAsync(target, $"""
            INSERT INTO learning."Skills" ("Id","IconicName","OrderInTree","Title")
                VALUES (gen_random_uuid(),'test-key',2,'Shared');
            CREATE ROLE {role} NOLOGIN NOSUPERUSER NOBYPASSRLS;
            GRANT USAGE ON SCHEMA learning TO {role};
            GRANT SELECT, INSERT ON learning."Skills" TO {role};
            SET LOCAL ROLE {role};
            SET LOCAL app.organization_id = '22222222-2222-2222-2222-222222222222';
            SET LOCAL app.platform_mode = 'off';
            """);
        const string insert = """
            INSERT INTO learning."Skills" ("Id","OrganizationId","IconicName","OrderInTree","Title")
                VALUES (gen_random_uuid(),'22222222-2222-2222-2222-222222222222','test-key',3,'After')
            """;
        await RunAsync(target, insert);
        (await ReadAsync(target, """
            SELECT string_agg("Title", ',' ORDER BY "Title") FROM learning."Skills" WHERE "IconicName" = 'test-key'
            """)).Should().Be("After,Shared");
        var duplicate = Assert.ThrowsAsync<PostgresException>(() => RunAsync(target, insert));
        duplicate!.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
        await transaction.RollbackAsync();
    }

    private static async Task RunAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<object?> ReadAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        return await command.ExecuteScalarAsync();
    }
}
