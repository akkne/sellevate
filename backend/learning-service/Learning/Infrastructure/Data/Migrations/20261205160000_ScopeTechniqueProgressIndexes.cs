using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Sellevate.Learning.Infrastructure.Data.Migrations;

[DbContext(typeof(LearningDbContext))]
[Migration("20261205160000_ScopeTechniqueProgressIndexes")]
public sealed class ScopeTechniqueProgressIndexes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_UserTechniqueProgress_OrganizationId_UserId_TechniqueId"
                ON "UserTechniqueProgress" ("OrganizationId", "UserId", "TechniqueId");
            CREATE INDEX IF NOT EXISTS "IX_UserTechniqueProgress_OrganizationId_UserId"
                ON "UserTechniqueProgress" ("OrganizationId", "UserId");
            DROP INDEX IF EXISTS "IX_UserTechniqueProgress_UserId_TechniqueId";
            DROP INDEX IF EXISTS "IX_UserTechniqueProgress_UserId";
            """);
    }

    /// <summary>The preceding model already uses these indexes. Keeping them on rollback
    /// preserves progress for people who have read the same technique in multiple workspaces.</summary>
    protected override void Down(MigrationBuilder migrationBuilder) { }
}
