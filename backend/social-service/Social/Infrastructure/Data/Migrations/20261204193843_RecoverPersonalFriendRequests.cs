using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sellevate.Social.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class RecoverPersonalFriendRequests : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            SET LOCAL app.platform_mode = 'on';
            SET LOCAL app.organization_id = '00000000-0000-8000-8000-000000000001';
            WITH pending AS (
                SELECT DISTINCT ON ("CanonicalLowId", "CanonicalHighId") "Id", "CanonicalLowId", "CanonicalHighId"
                FROM "Friendships"
                WHERE "OrganizationId" = "RequesterId" AND "Status" = 0
                ORDER BY "CanonicalLowId", "CanonicalHighId", "CreatedAt", "Id"
            )
            UPDATE "Friendships" AS friendship
            SET "OrganizationId" = '00000000-0000-8000-8000-000000000001'
            FROM pending
            WHERE friendship."Id" = pending."Id" AND NOT EXISTS (
                SELECT 1 FROM "Friendships" AS existing
                WHERE existing."OrganizationId" = '00000000-0000-8000-8000-000000000001'
                  AND existing."CanonicalLowId" = pending."CanonicalLowId"
                  AND existing."CanonicalHighId" = pending."CanonicalHighId"
            );
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Accepted requests may already have a conversation in the shared partition.
        // Keep their identifiers and ownership intact during a binary rollback.
    }
}
