using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sellevate.Learning.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class KeepReceivedProgramVersions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid[]>(
            name: "GuidebookProgramVersionIds",
            table: "ProgramEnrollments",
            type: "uuid[]",
            nullable: false,
            defaultValueSql: "'{}'::uuid[]");

        migrationBuilder.Sql("""
            UPDATE "ProgramEnrollments"
               SET "GuidebookProgramVersionIds" = ARRAY["PreviousProgramVersionId"]
             WHERE "PreviousProgramVersionId" IS NOT NULL;

            CREATE FUNCTION keep_guidebook_program_versions() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF OLD."ProgramVersionId" <> NEW."ProgramVersionId"
                   AND NOT (OLD."ProgramVersionId" = ANY(OLD."GuidebookProgramVersionIds")) THEN
                    NEW."GuidebookProgramVersionIds" := array_append(OLD."GuidebookProgramVersionIds", OLD."ProgramVersionId");
                END IF;
                RETURN NEW;
            END;
            $$;

            CREATE TRIGGER keep_guidebook_program_versions
            BEFORE UPDATE OF "ProgramVersionId" ON "ProgramEnrollments"
            FOR EACH ROW EXECUTE FUNCTION keep_guidebook_program_versions();
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TRIGGER keep_guidebook_program_versions ON "ProgramEnrollments";
            DROP FUNCTION keep_guidebook_program_versions();
            """);
        migrationBuilder.DropColumn(
            name: "GuidebookProgramVersionIds",
            table: "ProgramEnrollments");
    }
}
