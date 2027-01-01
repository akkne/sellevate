using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Sellevate.BuildingBlocks.Tenancy;

#nullable disable

namespace Sellevate.Learning.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class PublishSellevateCourse : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "IsArchived",
            table: "Topics",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<bool>(
            name: "IsArchived",
            table: "Skills",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<int>(
            name: "CoursePosition",
            table: "Lessons",
            type: "integer",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "CourseIntroductions",
            columns: table => new
            {
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CourseIntroductions", x => new { x.OrganizationId, x.UserId });
            });

        migrationBuilder.CreateIndex(
            name: "IX_Lessons_CoursePosition",
            table: "Lessons",
            column: "CoursePosition",
            unique: true,
            filter: "\"CoursePosition\" IS NOT NULL");

        migrationBuilder.AddCheckConstraint(
            name: "CK_Lessons_CoursePosition",
            table: "Lessons",
            sql: "\"CoursePosition\" IS NULL OR (\"OrganizationId\" IS NULL AND \"CoursePosition\" BETWEEN 1 AND 20)");
        migrationBuilder.EnableTenantRls("CourseIntroductions");

        using var stream = typeof(PublishSellevateCourse).Assembly.GetManifestResourceStream("SellevateCourse.json")!;
        using var reader = new StreamReader(stream);
        var blocks = reader.ReadToEnd();
        migrationBuilder.Sql($"""
            DO $publish$
            DECLARE
                course_id uuid;
                topic_id uuid;
                lesson_id uuid;
                block record;
                lesson record;
            BEGIN
                SELECT "Id" INTO course_id FROM "Skills"
                WHERE "OrganizationId" IS NULL AND "IconicName" = 'sales-basics';
                IF course_id IS NULL THEN
                    course_id := '9a328b5d-e45b-4bb5-a326-3aca15c96412';
                    INSERT INTO "Skills" ("Id", "IconicName", "OrderInTree", "Stage", "Title")
                    VALUES (course_id, 'sales-basics', 1, 'preparation', 'Обучение by Sellevate');
                ELSE
                    UPDATE "Skills" SET "Title" = 'Обучение by Sellevate' WHERE "Id" = course_id;
                END IF;

                FOR block IN SELECT * FROM jsonb_array_elements($blocks${blocks}$blocks$::jsonb) WITH ORDINALITY AS b(data, n)
                LOOP
                    SELECT "Id" INTO topic_id FROM "Topics"
                    WHERE "OrganizationId" IS NULL AND "IconicName" = block.data->>'slug';
                    IF topic_id IS NULL THEN
                        topic_id := (block.data->>'id')::uuid;
                        INSERT INTO "Topics" ("Id", "SkillId", "IconicName", "Title", "OrderInSkill")
                        VALUES (topic_id, course_id, block.data->>'slug', block.data->>'title', block.n);
                    ELSE
                        UPDATE "Topics" SET "SkillId" = course_id, "Title" = block.data->>'title', "OrderInSkill" = block.n
                        WHERE "Id" = topic_id;
                    END IF;

                    FOR lesson IN SELECT * FROM jsonb_array_elements(block.data->'lessons') WITH ORDINALITY AS l(data, n)
                    LOOP
                        SELECT "Id" INTO lesson_id FROM "Lessons" WHERE "OrganizationId" IS NULL AND
                            ("Id" = (lesson.data->>'id')::uuid OR ("TopicId" = topic_id AND "Title" = lesson.data->>'title'))
                        ORDER BY ("Id" = (lesson.data->>'id')::uuid) DESC, "IsArchived", "Id" LIMIT 1;
                        IF lesson_id IS NULL THEN
                            lesson_id := (lesson.data->>'id')::uuid;
                            INSERT INTO "Lessons" ("Id", "TopicId", "Slug", "Title", "OrderInTopic")
                            VALUES (lesson_id, topic_id, 'lesson-' || replace(lesson_id::text, '-', ''), lesson.data->>'title', lesson.n);
                        END IF;
                        UPDATE "Lessons" SET "TopicId" = topic_id, "Title" = lesson.data->>'title',
                            "OrderInTopic" = lesson.n, "CoursePosition" = (block.n - 1) * 5 + lesson.n, "IsArchived" = false
                        WHERE "Id" = lesson_id;

                    END LOOP;
                END LOOP;

                UPDATE "Lessons" SET "IsArchived" = true WHERE "OrganizationId" IS NULL AND "CoursePosition" IS NULL;
                UPDATE "Topics" t SET "IsArchived" = true WHERE t."OrganizationId" IS NULL
                    AND NOT EXISTS (SELECT 1 FROM "Lessons" l WHERE l."TopicId" = t."Id" AND l."CoursePosition" IS NOT NULL);
                UPDATE "Skills" SET "IsArchived" = true WHERE "OrganizationId" IS NULL AND "Id" <> course_id;

                -- On a fresh installation the guidebook migration ran before the lessons existed.
                UPDATE "Techniques" article SET "PrimarySkillId" = course_id,
                    "Body" = CASE WHEN right(article."Body", length('Урок «' || l."Title" || '»')) = 'Урок «' || l."Title" || '»'
                        THEN left(article."Body", -length('Урок «' || l."Title" || '»'))
                            || '[Урок «' || l."Title" || '»](/session/' || l."Id" || ')'
                        ELSE article."Body" END
                FROM "Lessons" l WHERE l."CoursePosition" = article."SortOrder" AND article."OrganizationId" IS NULL
                    AND article."Id" = md5('phone-course/' || article."Slug")::uuid;
            END $publish$;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "CourseIntroductions");

        migrationBuilder.DropIndex(
            name: "IX_Lessons_CoursePosition",
            table: "Lessons");

        migrationBuilder.DropCheckConstraint(
            name: "CK_Lessons_CoursePosition",
            table: "Lessons");

        migrationBuilder.DropColumn(
            name: "IsArchived",
            table: "Topics");

        migrationBuilder.DropColumn(
            name: "IsArchived",
            table: "Skills");

        migrationBuilder.DropColumn(
            name: "CoursePosition",
            table: "Lessons");
    }
}
