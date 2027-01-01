using Microsoft.EntityFrameworkCore.Migrations;

namespace Sellevate.BuildingBlocks.Persistence;

/// <summary>
/// Reconciles the indexes formerly deployed outside EF. The target database is offline during
/// cutover, so PostgreSQL can build the indexes and retire the old uniqueness rules atomically.
/// Keep these definitions frozen with their migrations, independent of the current EF model.
/// </summary>
public static class TenantIndexMigration
{
    public sealed record Definition(
        string Name,
        string Table,
        string[] Columns,
        bool Unique = false,
        bool DescendingLast = false,
        string? WhereNull = null,
        string? WhereNotNull = null)
    {
        internal string Sql(string schema)
        {
            var keys = Columns.Select(Quote);
            var order = DescendingLast ? " DESC" : "";
            var filter = WhereNull is not null ? $" WHERE ({Quote(WhereNull)} IS NULL)"
                : WhereNotNull is not null ? $" WHERE ({Quote(WhereNotNull)} IS NOT NULL)" : "";
            var unique = Unique ? "UNIQUE " : "";
            return $"CREATE {unique}INDEX {Quote(Name)} ON {schema}.{Quote(Table)} USING btree ({string.Join(", ", keys)}{order}){filter}";
        }

        private static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";
    }

    /// <summary>
    /// PostgreSQL keeps invalid indexes after interrupted concurrent builds. Also reject name
    /// collisions, different keys, predicates, ordering or uniqueness and special-purpose indexes.
    /// Drop only the named legacy unique indexes, after verifying all replacements.
    /// </summary>
    public static void ReconcileTenantIndexes(
        this MigrationBuilder migration,
        string schema,
        Definition[] required,
        Definition[]? superseded = null)
    {
        if (schema.Length == 0 || !schema.All(char.IsAsciiLetterLower) || required.Length == 0
            || superseded?.Any(index => !index.Unique) == true)
        {
            throw new ArgumentException("Expected a module schema, required indexes and optional legacy unique indexes.");
        }

        static string Literal(string value) => "'" + value.Replace("'", "''") + "'";

        string Row(Definition index, bool retire) =>
            $"({Literal(index.Name)}, {Literal(index.Sql(schema))}, {(retire ? "true" : "false")})";

        var definitions = required.Select(index => Row(index, false))
            .Concat((superseded ?? []).Select(index => Row(index, true)));
        migration.Sql($$"""
            DO $tenant_indexes$
            DECLARE
                expected record;
                index_oid oid;
            BEGIN
                IF current_schema IS DISTINCT FROM '{{schema}}' THEN
                    RAISE EXCEPTION 'Expected search_path for the {{schema}} module';
                END IF;

                FOR expected IN
                    SELECT * FROM (VALUES
                        {{string.Join(",\n            ", definitions)}}
                    ) AS indexes(name, ddl, retire)
                    ORDER BY retire, name
                LOOP
                    index_oid := to_regclass(format('{{schema}}.%I', expected.name));
                    IF index_oid IS NULL THEN
                        IF expected.retire THEN
                            CONTINUE;
                        END IF;
                        EXECUTE expected.ddl;
                        index_oid := to_regclass(format('{{schema}}.%I', expected.name));
                    END IF;

                    IF NOT EXISTS (
                        SELECT 1 FROM pg_index i
                        WHERE i.indexrelid = index_oid
                            AND i.indisvalid AND i.indisready AND i.indislive
                            AND NOT i.indisprimary AND NOT i.indisexclusion
                            AND NOT (expected.retire AND (i.indisreplident OR i.indisclustered))
                            AND pg_get_indexdef(i.indexrelid) = expected.ddl
                    ) THEN
                        RAISE EXCEPTION 'Unexpected or invalid index {{schema}}.%, refusing to change tenant indexes', expected.name;
                    END IF;

                    IF expected.retire THEN
                        EXECUTE format('DROP INDEX {{schema}}.%I', expected.name);
                    END IF;
                END LOOP;
            END
            $tenant_indexes$;
            """);
    }
}
