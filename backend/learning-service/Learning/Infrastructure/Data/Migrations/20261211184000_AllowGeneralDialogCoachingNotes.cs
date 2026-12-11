using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Sellevate.Learning.Infrastructure.Data.Migrations;

[DbContext(typeof(LearningDbContext))]
[Migration("20261211184000_AllowGeneralDialogCoachingNotes")]
public sealed class AllowGeneralDialogCoachingNotes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "DialogReviewNotes"
                DROP CONSTRAINT "CK_DialogReviewNotes_CoachingNoteQuote",
                ADD CONSTRAINT "CK_DialogReviewNotes_CoachingNoteQuote" CHECK (
                    "Kind" <> 'coaching_note'
                    OR ("QuotedText" IS NOT NULL AND length(btrim("QuotedText")) > 0)
                    OR ("QuotedText" IS NULL AND "QuotedFromMessageIndex" IS NULL AND "QuotedToMessageIndex" IS NULL)
                );
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Preserve general notes already sent. Only subsequent writes are subject to the old rule.
        migrationBuilder.Sql("""
            ALTER TABLE "DialogReviewNotes"
                DROP CONSTRAINT "CK_DialogReviewNotes_CoachingNoteQuote",
                ADD CONSTRAINT "CK_DialogReviewNotes_CoachingNoteQuote" CHECK (
                    "Kind" <> 'coaching_note'
                    OR ("QuotedText" IS NOT NULL AND length(btrim("QuotedText")) > 0)
                ) NOT VALID;
            """);
    }
}
