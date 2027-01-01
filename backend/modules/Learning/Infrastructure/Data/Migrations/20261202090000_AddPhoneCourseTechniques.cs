using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Sellevate.Learning.Infrastructure.Data.Migrations;

[DbContext(typeof(LearningDbContext))]
[Migration("20261202090000_AddPhoneCourseTechniques")]
public sealed class AddPhoneCourseTechniques : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        using var resource = typeof(AddPhoneCourseTechniques).Assembly.GetManifestResourceStream("PhoneCourseTechniques.json")!;
        using var reader = new StreamReader(resource);
        var articles = reader.ReadToEnd();
        migrationBuilder.Sql($"""
            INSERT INTO "Techniques" (
                "Id", "Slug", "Name", "Summary", "Body", "CaseJson", "Tags",
                "PrimarySkillId", "Difficulty", "SortOrder", "CreatedAt", "UpdatedAt")
            SELECT md5('phone-course/' || (article->>'slug'))::uuid, article->>'slug', article->>'name', article->>'summary',
                   array_to_string(ARRAY(SELECT jsonb_array_elements_text(article->'paragraphs')), E'\n\n')
                   || E'\n\n### Проверь себя\n\n' || (article->>'practice')
                   || E'\n\n' || CASE WHEN source."Id" IS NULL THEN 'Урок «' || (article->>'lesson') || '»'
                           ELSE '[Урок «' || (article->>'lesson') || '»](/session/' || source."Id" || ')' END,
                   jsonb_build_object('title', article->>'exampleTitle',
                       'body', array_to_string(ARRAY(SELECT jsonb_array_elements_text(article->'exampleParagraphs')), E'\n\n')),
                   ARRAY(SELECT jsonb_array_elements_text(article->'tags')),
                   skill."Id", (article->>'difficulty')::integer, ordinality, now(), now()
            FROM jsonb_array_elements($articles${articles}$articles$::jsonb) WITH ORDINALITY AS course(article, ordinality)
            LEFT JOIN "Skills" skill ON skill."OrganizationId" IS NULL AND skill."IconicName" = 'sales-basics'
            LEFT JOIN LATERAL (
                SELECT l."Id" FROM "Lessons" l JOIN "Topics" t ON t."Id" = l."TopicId"
                WHERE t."SkillId" = skill."Id" AND l."OrganizationId" IS NULL AND NOT l."IsArchived"
                  AND l."Title" = article->>'lesson'
                ORDER BY t."OrderInSkill", l."OrderInTopic", l."Id" LIMIT 1
            ) source ON true
            ON CONFLICT DO NOTHING;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DELETE FROM "Techniques" WHERE "OrganizationId" IS NULL
              AND "Id" = md5('phone-course/' || "Slug")::uuid;
            """);
    }
}
