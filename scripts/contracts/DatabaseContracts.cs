using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Sellevate.Api;

namespace Sellevate.Contracts;

internal static class DatabaseContracts
{
    internal static void Write(string directory, ApiModules.Module[] modules)
    {
        Directory.CreateDirectory(directory);
        foreach (var module in modules.OrderBy(item => item.Storage!.Schema, StringComparer.Ordinal))
        {
            var storage = module.Storage!;
            var factoryType = module.Assembly.DefinedTypes.Single(type =>
                typeof(IDesignTimeDbContextFactory<DbContext>).IsAssignableFrom(type) && !type.IsAbstract);
            var factory = (IDesignTimeDbContextFactory<DbContext>)Activator.CreateInstance(factoryType)!;
            using var context = factory.CreateDbContext([]);
            var schema = Describe(context, storage);
            File.WriteAllText(Path.Combine(directory, storage.Schema + ".sql"), schema);
            Console.WriteLine($"{storage.Schema} · {storage.Tables.Length} таблиц, " +
                $"{storage.ProtectedTables.Length} с RLS, {storage.Migrations.Length} миграций");
        }
    }

    private static string Describe(DbContext context, SqlModule module)
    {
        var migrations = context.GetService<IMigrationsAssembly>();
        var entities = context.Model.GetEntityTypes().Where(entity => entity.GetTableName() is not null).ToArray();
        if (context.Model.GetDefaultSchema() != module.Schema
            || !module.Migrations.SequenceEqual(migrations.Migrations.Keys, StringComparer.Ordinal)
            || !module.Tables.ToHashSet().SetEquals(entities.Select(entity => entity.GetTableName()!)))
        {
            throw new InvalidOperationException($"Различаются модели хоста и EF для {module.Schema}.");
        }

        var sql = new StringBuilder();
        sql.AppendLine($"-- Sellevate.Api / {module.Schema}. Снимок для сверки, без записи в базу.");
        sql.AppendLine("-- При установке используйте Sellevate.Api --migrate-only и инструкцию переноса.");
        sql.AppendLine("BEGIN;");
        sql.AppendLine($"SET LOCAL search_path = \"{module.Schema}\";");
        sql.AppendLine(context.Database.GenerateCreateScript().Trim());
        sql.AppendLine();
        sql.AppendLine("-- История EF в этой схеме");
        sql.AppendLine(context.GetService<IHistoryRepository>().GetCreateScript().Trim());
        var policies = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var extras = new List<string>();
        foreach (var (id, type) in migrations.Migrations)
        {
            sql.AppendLine($"-- {id}");
            var migration = migrations.CreateMigration(type, context.Database.ProviderName!);
            foreach (var operation in migration.UpOperations.OfType<SqlOperation>())
            {
                CollectSql(operation.Sql.Trim(), policies, extras);
            }
        }

        if (!module.ProtectedTables.ToHashSet().SetEquals(policies.Keys))
        {
            throw new InvalidOperationException($"Список политик RLS в миграциях {module.Schema} отличается от хоста.");
        }

        foreach (var block in extras.Concat(policies.Values))
        {
            sql.AppendLine();
            sql.AppendLine(block);
        }

        sql.AppendLine("ROLLBACK;");
        return sql.ToString().ReplaceLineEndings("\n");
    }

    /// <summary>
    /// GenerateCreateScript covers the model only. The migration operations retain the exact SQL
    /// for the effective policies, trigger definitions and installation metadata.
    /// </summary>
    private static void CollectSql(string statement, IDictionary<string, string> policies, List<string> extras)
    {
        if (statement.Contains("ROW LEVEL SECURITY", StringComparison.Ordinal))
        {
            var match = Regex.Match(statement, """^ALTER TABLE (?:\"?\w+\"?\.)?\"(?<table>\w+)\" ENABLE ROW LEVEL SECURITY;""");
            if (!match.Success || !statement.Contains("FORCE ROW LEVEL SECURITY;", StringComparison.Ordinal)
                || !statement.Contains("CREATE POLICY ", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Проверьте формирование SQL для изменённой политики RLS.");
            }

            policies[match.Groups["table"].Value] = statement;
        }

        var function = Regex.Match(statement, @"(?m)^CREATE (?:OR REPLACE )?FUNCTION ");
        if (function.Success)
        {
            extras.Add(statement[function.Index..]);
        }

        var change = Regex.Match(statement, @"(?m)^ALTER FUNCTION [^;]+;");
        if (change.Success)
        {
            extras.Add(change.Value);
        }

        if (statement.StartsWith("CREATE TABLE ", StringComparison.Ordinal))
        {
            extras.Add(statement[..(statement.IndexOf(';') + 1)]);
        }
    }
}
