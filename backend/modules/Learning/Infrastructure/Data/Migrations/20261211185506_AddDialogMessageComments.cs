using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sellevate.Learning.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class AddDialogMessageComments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "MessageComments",
            table: "DialogReviewNotes",
            type: "jsonb",
            nullable: true);

        migrationBuilder.Sql("""
            ALTER TABLE "DialogReviewNotes"
                DROP CONSTRAINT "CK_DialogReviewNotes_Comment",
                ADD CONSTRAINT "CK_DialogReviewNotes_Comment"
                CHECK (length(btrim("Comment")) > 0 OR
                    ("Kind" = 'coaching_note' AND COALESCE(jsonb_array_length("MessageComments"), 0) > 0));
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DO $$
            BEGIN
                IF EXISTS (SELECT 1 FROM "DialogReviewNotes" WHERE jsonb_array_length("MessageComments") > 0) THEN
                    RAISE EXCEPTION 'Cannot remove stored comments on dialog messages.';
                END IF;
            END $$;
            ALTER TABLE "DialogReviewNotes"
                DROP CONSTRAINT "CK_DialogReviewNotes_Comment",
                ADD CONSTRAINT "CK_DialogReviewNotes_Comment" CHECK (length(btrim("Comment")) > 0);
            """);
        migrationBuilder.DropColumn(
            name: "MessageComments",
            table: "DialogReviewNotes");
    }
}
