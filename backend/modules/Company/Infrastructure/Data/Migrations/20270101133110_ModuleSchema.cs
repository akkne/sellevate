using Microsoft.EntityFrameworkCore.Migrations;
using Sellevate.BuildingBlocks.Persistence;

#nullable disable

namespace Sellevate.Company.Infrastructure.Data.Migrations;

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
                IF current_schema IS DISTINCT FROM 'company' THEN
                    RAISE EXCEPTION 'Expected search_path for the company module';
                END IF;
                FOREACH expected IN ARRAY ARRAY[
                    'CallLogEntries',
                    'Companies',
                    'CompanyContacts',
                    'CompanyPersonas',
                    'PracticeCalls'
                ] LOOP
                    IF to_regclass(format('company.%I', expected)) IS NULL THEN
                        RAISE EXCEPTION 'Missing company table %', expected;
                    END IF;
                END LOOP;
            END
            $migration$;
            """);

        migrationBuilder.AddColumn<Guid>(
            name: "FollowUpClaimId",
            schema: "company",
            table: "Companies",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "FollowUpClaimUntil",
            schema: "company",
            table: "Companies",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.ReconcileTenantIndexes("company",
        [
            new("IX_CallLogEntries_CompanyId", "CallLogEntries", ["CompanyId"]),
            new("IX_CallLogEntries_OrganizationId_CompanyId_OccurredAt", "CallLogEntries", ["OrganizationId", "CompanyId", "OccurredAt"], DescendingLast: true),
            new("IX_CallLogEntries_OrganizationId_UserId", "CallLogEntries", ["OrganizationId", "UserId"]),
            new("IX_Companies_OrganizationId_NextActionAt", "Companies", ["OrganizationId", "NextActionAt"], WhereNotNull: "NextActionAt"),
            new("IX_Companies_OrganizationId_UserId", "Companies", ["OrganizationId", "UserId"]),
            new("IX_CompanyContacts_CompanyId", "CompanyContacts", ["CompanyId"]),
            new("IX_CompanyContacts_OrganizationId_CompanyId_CreatedAt", "CompanyContacts", ["OrganizationId", "CompanyId", "CreatedAt"], DescendingLast: true),
            new("IX_CompanyContacts_OrganizationId_UserId", "CompanyContacts", ["OrganizationId", "UserId"]),
            new("IX_CompanyPersonas_CompanyId", "CompanyPersonas", ["CompanyId"]),
            new("IX_CompanyPersonas_OrganizationId_CompanyId_CreatedAt", "CompanyPersonas", ["OrganizationId", "CompanyId", "CreatedAt"], DescendingLast: true),
            new("IX_CompanyPersonas_OrganizationId_UserId", "CompanyPersonas", ["OrganizationId", "UserId"]),
            new("IX_PracticeCalls_CompanyId", "PracticeCalls", ["CompanyId"]),
            new("IX_PracticeCalls_OrganizationId_CompanyId_CreatedAt", "PracticeCalls", ["OrganizationId", "CompanyId", "CreatedAt"], DescendingLast: true),
            new("IX_PracticeCalls_OrganizationId_UserId", "PracticeCalls", ["OrganizationId", "UserId"]),
        ]);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => throw new NotSupportedException("A downgrade requires a verified database restore.");
}
