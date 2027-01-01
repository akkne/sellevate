using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sellevate.Learning.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class RecordAssignmentIssueTime : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // One timestamp for the installation. Recovery must not replay imported notifications.
        migrationBuilder.Sql("""
            CREATE TABLE learning."__MonolithActivation" (
                "Id" integer PRIMARY KEY CHECK ("Id" = 1),
                "SinceUtc" timestamp with time zone NOT NULL,
                "SeedState" text NOT NULL DEFAULT 'imported' CHECK ("SeedState" IN ('imported', 'pending', 'complete'))
            );
            INSERT INTO learning."__MonolithActivation" ("Id", "SinceUtc") VALUES (1, clock_timestamp());
            """);

        migrationBuilder.AddColumn<DateTime>(
            name: "IssuedAt",
            schema: "learning",
            table: "AssignmentProgressRecords",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_AssignmentProgressRecords_IssuedAt_OrganizationId",
            schema: "learning",
            table: "AssignmentProgressRecords",
            columns: new[] { "IssuedAt", "OrganizationId" },
            filter: "\"IssuedAt\" IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
        => throw new NotSupportedException("A downgrade requires a verified database restore.");
}
