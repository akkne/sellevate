using Microsoft.EntityFrameworkCore.Migrations;
using Sellevate.BuildingBlocks.Persistence;

#nullable disable

namespace Sellevate.Ai.Infrastructure.Data.Migrations;

/// <summary>
/// Existing installations import all objects into the module schema before running EF.
/// On an empty installation the historical migrations run directly in that same schema.
/// </summary>
public partial class ModuleSchema : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DO $migration$
            DECLARE
                expected text;
            BEGIN
                IF current_schema IS DISTINCT FROM 'ai' THEN
                    RAISE EXCEPTION 'Expected search_path for the ai module';
                END IF;
                FOREACH expected IN ARRAY ARRAY[
                    'AiUsageRecords',
                    'DialogBundles',
                    'DialogModes',
                    'OrganizationProfileReplicas',
                    'OrganizationQuotas',
                    'UserReplicas'
                ] LOOP
                    IF to_regclass(format('ai.%I', expected)) IS NULL THEN
                        RAISE EXCEPTION 'Missing ai table %', expected;
                    END IF;
                END LOOP;
            END
            $migration$;
            """);

        migrationBuilder.ReconcileTenantIndexes("ai",
        [
            new("IX_DialogBundles_OrganizationId_SortOrder", "DialogBundles", ["OrganizationId", "SortOrder"]),
            new("IX_DialogModes_BundleId_Key_Global", "DialogModes", ["BundleId", "Key"], Unique: true, WhereNull: "OrganizationId"),
            new("IX_DialogModes_OrganizationId_BundleId_Key", "DialogModes", ["OrganizationId", "BundleId", "Key"], Unique: true, WhereNotNull: "OrganizationId"),
        ],
        [
            new("IX_DialogModes_BundleId_Key", "DialogModes", ["BundleId", "Key"], Unique: true),
        ]);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => throw new NotSupportedException("A downgrade requires a verified database restore.");
}
