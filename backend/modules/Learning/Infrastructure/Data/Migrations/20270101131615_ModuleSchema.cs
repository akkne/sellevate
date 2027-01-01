using Microsoft.EntityFrameworkCore.Migrations;
using Sellevate.BuildingBlocks.Persistence;

#nullable disable

namespace Sellevate.Learning.Infrastructure.Data.Migrations;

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
                IF current_schema IS DISTINCT FROM 'learning' THEN
                    RAISE EXCEPTION 'Expected search_path for the learning module';
                END IF;
                FOREACH expected IN ARRAY ARRAY[
                    'AssignmentProgressRecords',
                    'Assignments',
                    'ContentAdaptationItems',
                    'ContentAdaptationJobs',
                    'ContentGenerationJobs',
                    'CourseIntroductions',
                    'DailyQuotes',
                    'DialogReviewNotes',
                    'ExerciseTypePrompts',
                    'Exercises',
                    'LessonVersions',
                    'Lessons',
                    'OrganizationProfileReplicas',
                    'ProgramEnrollments',
                    'ProgramItems',
                    'ProgramVersions',
                    'ReferenceMaterials',
                    'SkillStages',
                    'Skills',
                    'TeamSkillGapDismissals',
                    'TechniqueCoaches',
                    'TechniqueSkills',
                    'Techniques',
                    'Topics',
                    'UserDialogScores',
                    'UserExerciseAttempts',
                    'UserLessonProgressRecords',
                    'UserReplicas',
                    'UserSkillProgressRecords',
                    'UserTechniqueProgress'
                ] LOOP
                    IF to_regclass(format('learning.%I', expected)) IS NULL THEN
                        RAISE EXCEPTION 'Missing learning table %', expected;
                    END IF;
                END LOOP;
                -- Only a fresh replay of the historical migrations creates this table.
                -- The transfer script keeps its contents in the original database and full dump.
                IF to_regclass('learning."OutboxMessages"') IS NOT NULL THEN
                    LOCK TABLE learning."OutboxMessages" IN ACCESS EXCLUSIVE MODE;
                    IF EXISTS (SELECT 1 FROM learning."OutboxMessages") THEN
                        RAISE EXCEPTION 'Refusing to discard a nonempty legacy outbox in learning';
                    END IF;
                    DROP TABLE learning."OutboxMessages";
                END IF;
            END
            $migration$;

            ALTER FUNCTION learning.program_item_reject_frozen_change()
                SET search_path = pg_catalog, learning, pg_temp;
            """);

        migrationBuilder.CreateTable(
            name: "AssignmentReminderRequests",
            schema: "learning",
            columns: table => new
            {
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                AssignmentId = table.Column<Guid>(type: "uuid", nullable: false),
                RequestedBy = table.Column<Guid>(type: "uuid", nullable: false),
                Scope = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                RecipientIds = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                RequestedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ProcessedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AssignmentReminderRequests", x => new { x.OrganizationId, x.RequestId });
                table.ForeignKey(
                    name: "FK_AssignmentReminderRequests_Assignments_AssignmentId",
                    column: x => x.AssignmentId,
                    principalSchema: "learning",
                    principalTable: "Assignments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AssignmentReminderRequests_AssignmentId",
            schema: "learning",
            table: "AssignmentReminderRequests",
            column: "AssignmentId");

        migrationBuilder.CreateIndex(
            name: "IX_AssignmentReminderRequests_OrganizationId_RequestedAt",
            schema: "learning",
            table: "AssignmentReminderRequests",
            columns: new[] { "OrganizationId", "RequestedAt" },
            filter: "\"ProcessedAt\" IS NULL");

        migrationBuilder.Sql("""
            ALTER TABLE "learning"."AssignmentReminderRequests" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "learning"."AssignmentReminderRequests" FORCE ROW LEVEL SECURITY;
            CREATE POLICY "AssignmentReminderRequests_tenant_isolation" ON "learning"."AssignmentReminderRequests"
                USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on'
                    OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
                WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);
            """);

        migrationBuilder.ReconcileTenantIndexes("learning",
        [
            new("IX_Exercises_LessonId", "Exercises", ["LessonId"]),
            new("IX_Exercises_OrganizationId_LessonId_OrderInLesson", "Exercises", ["OrganizationId", "LessonId", "OrderInLesson"]),
            new("IX_Lessons_OrganizationId_TopicId_OrderInTopic", "Lessons", ["OrganizationId", "TopicId", "OrderInTopic"]),
            new("IX_Lessons_TopicId", "Lessons", ["TopicId"]),
            new("IX_ReferenceMaterials_OrganizationId_SkillId_SortOrder", "ReferenceMaterials", ["OrganizationId", "SkillId", "SortOrder"]),
            new("IX_Skills_IconicName_Global", "Skills", ["IconicName"], Unique: true, WhereNull: "OrganizationId"),
            new("IX_Skills_OrganizationId_IconicName", "Skills", ["OrganizationId", "IconicName"], Unique: true),
            new("IX_Skills_OrganizationId_Stage", "Skills", ["OrganizationId", "Stage"]),
            new("IX_Techniques_OrganizationId_PrimarySkillId", "Techniques", ["OrganizationId", "PrimarySkillId"]),
            new("IX_Techniques_OrganizationId_Slug", "Techniques", ["OrganizationId", "Slug"], Unique: true),
            new("IX_Techniques_OrganizationId_SortOrder", "Techniques", ["OrganizationId", "SortOrder"]),
            new("IX_Techniques_Slug_Global", "Techniques", ["Slug"], Unique: true, WhereNull: "OrganizationId"),
            new("IX_Topics_IconicName_Global", "Topics", ["IconicName"], Unique: true, WhereNull: "OrganizationId"),
            new("IX_Topics_OrganizationId_IconicName", "Topics", ["OrganizationId", "IconicName"], Unique: true),
            new("IX_Topics_OrganizationId_SkillId_OrderInSkill", "Topics", ["OrganizationId", "SkillId", "OrderInSkill"]),
            new("IX_Topics_SkillId", "Topics", ["SkillId"]),
            new("IX_UserExerciseAttempts_OrganizationId_LessonVersionId_Exercis~", "UserExerciseAttempts", ["OrganizationId", "LessonVersionId", "ExerciseId"]),
            new("IX_UserExerciseAttempts_OrganizationId_UserId_ExerciseId", "UserExerciseAttempts", ["OrganizationId", "UserId", "ExerciseId"]),
            new("IX_UserLessonProgressRecords_OrganizationId_LessonVersionId", "UserLessonProgressRecords", ["OrganizationId", "LessonVersionId"]),
            new("IX_UserLessonProgressRecords_OrganizationId_UserId_LessonId", "UserLessonProgressRecords", ["OrganizationId", "UserId", "LessonId"]),
            new("IX_UserSkillProgressRecords_OrganizationId_UserId_SkillId", "UserSkillProgressRecords", ["OrganizationId", "UserId", "SkillId"]),
            new("IX_UserTechniqueProgress_OrganizationId_UserId", "UserTechniqueProgress", ["OrganizationId", "UserId"]),
            new("IX_UserTechniqueProgress_OrganizationId_UserId_TechniqueId", "UserTechniqueProgress", ["OrganizationId", "UserId", "TechniqueId"], Unique: true),
        ],
        [
            new("IX_Skills_IconicName", "Skills", ["IconicName"], Unique: true),
            new("IX_Techniques_Slug", "Techniques", ["Slug"], Unique: true),
            new("IX_Topics_IconicName", "Topics", ["IconicName"], Unique: true),
        ]);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => throw new NotSupportedException("A downgrade requires a verified database restore.");
}
