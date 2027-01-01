using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sellevate.Organization.Infrastructure.Data.Migrations;

/// <summary>
/// Existing installations import all objects into the module schema before running EF.
/// On an empty installation the historical migrations run directly in that same schema.
/// </summary>
public partial class ModuleSchema : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
        => migrationBuilder.Sql("""
            DO $migration$
            DECLARE
                expected text;
            BEGIN
                IF current_schema IS DISTINCT FROM 'organization' THEN
                    RAISE EXCEPTION 'Expected search_path for the organization module';
                END IF;
                FOREACH expected IN ARRAY ARRAY[
                    'DemoRequests',
                    'OrganizationProfiles',
                    'Organizations'
                ] LOOP
                    IF to_regclass(format('organization.%I', expected)) IS NULL THEN
                        RAISE EXCEPTION 'Missing organization table %', expected;
                    END IF;
                END LOOP;
            END
            $migration$;
            """);

    protected override void Down(MigrationBuilder migrationBuilder)
        => throw new NotSupportedException("A downgrade requires a verified database restore.");
}
