using Microsoft.EntityFrameworkCore.Migrations;
using Sellevate.BuildingBlocks.Persistence;

#nullable disable

namespace Sellevate.Gamification.Infrastructure.Data.Migrations;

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
                IF current_schema IS DISTINCT FROM 'gamification' THEN
                    RAISE EXCEPTION 'Expected search_path for the gamification module';
                END IF;
                FOREACH expected IN ARRAY ARRAY[
                    'Achievements',
                    'ExerciseTypeRewards',
                    'GamificationSettings',
                    'LeagueMemberships',
                    'LeagueSettings',
                    'LeagueTiers',
                    'Leagues',
                    'StreakMilestones',
                    'UserAchievements',
                    'UserLearningProgress',
                    'UserReplicas',
                    'UserStreaks',
                    'UserXpRecords'
                ] LOOP
                    IF to_regclass(format('gamification.%I', expected)) IS NULL THEN
                        RAISE EXCEPTION 'Missing gamification table %', expected;
                    END IF;
                END LOOP;
                -- Only a fresh replay of the historical migrations creates this table.
                -- The transfer script keeps its contents in the original database and full dump.
                IF to_regclass('gamification."OutboxMessages"') IS NOT NULL THEN
                    LOCK TABLE gamification."OutboxMessages" IN ACCESS EXCLUSIVE MODE;
                    IF EXISTS (SELECT 1 FROM gamification."OutboxMessages") THEN
                        RAISE EXCEPTION 'Refusing to discard a nonempty legacy outbox in gamification';
                    END IF;
                    DROP TABLE gamification."OutboxMessages";
                END IF;
            END
            $migration$;
            """);

        migrationBuilder.CreateTable(
            name: "CompletedActivities",
            schema: "gamification",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                SubjectId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CompletedActivities", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_CompletedActivities_OrganizationId_UserId_Kind_SubjectId",
            schema: "gamification",
            table: "CompletedActivities",
            columns: new[] { "OrganizationId", "UserId", "Kind", "SubjectId" },
            unique: true);

        migrationBuilder.Sql("""
            ALTER TABLE "gamification"."CompletedActivities" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "gamification"."CompletedActivities" FORCE ROW LEVEL SECURITY;
            CREATE POLICY "CompletedActivities_tenant_isolation" ON "gamification"."CompletedActivities"
                USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on'
                    OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
                WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);
            """);

        migrationBuilder.ReconcileTenantIndexes("gamification",
        [
            new("IX_LeagueMemberships_OrganizationId_LeagueId", "LeagueMemberships", ["OrganizationId", "LeagueId"]),
            new("IX_LeagueMemberships_OrganizationId_UserId_LeagueId", "LeagueMemberships", ["OrganizationId", "UserId", "LeagueId"], Unique: true),
            new("IX_UserXpRecords_OrganizationId_UserId", "UserXpRecords", ["OrganizationId", "UserId"]),
        ],
        [
            new("IX_LeagueMemberships_UserId_LeagueId", "LeagueMemberships", ["UserId", "LeagueId"], Unique: true),
        ]);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => throw new NotSupportedException("A downgrade requires a verified database restore.");
}
