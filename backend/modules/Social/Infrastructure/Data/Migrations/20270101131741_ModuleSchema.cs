using Microsoft.EntityFrameworkCore.Migrations;
using Sellevate.BuildingBlocks.Persistence;

#nullable disable

namespace Sellevate.Social.Infrastructure.Data.Migrations;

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
                IF current_schema IS DISTINCT FROM 'social' THEN
                    RAISE EXCEPTION 'Expected search_path for the social module';
                END IF;
                FOREACH expected IN ARRAY ARRAY[
                    'DiscussPhotos',
                    'DiscussReplies',
                    'DiscussTags',
                    'DiscussThreadTags',
                    'DiscussThreads',
                    'DiscussVotes',
                    'Friendships',
                    'UserReplicas'
                ] LOOP
                    IF to_regclass(format('social.%I', expected)) IS NULL THEN
                        RAISE EXCEPTION 'Missing social table %', expected;
                    END IF;
                END LOOP;
            END
            $migration$;
            """);

        migrationBuilder.ReconcileTenantIndexes("social",
        [
            new("IX_DiscussPhotos_OrganizationId_OwnerType_OwnerId_OrderIndex", "DiscussPhotos", ["OrganizationId", "OwnerType", "OwnerId", "OrderIndex"]),
            new("IX_DiscussReplies_OrganizationId_AuthorId", "DiscussReplies", ["OrganizationId", "AuthorId"]),
            new("IX_DiscussReplies_OrganizationId_ThreadId_CreatedAt", "DiscussReplies", ["OrganizationId", "ThreadId", "CreatedAt"]),
            new("IX_DiscussReplies_ThreadId", "DiscussReplies", ["ThreadId"]),
            new("IX_DiscussTags_OrganizationId_IsCurated", "DiscussTags", ["OrganizationId", "IsCurated"]),
            new("IX_DiscussThreads_OrganizationId_AuthorId", "DiscussThreads", ["OrganizationId", "AuthorId"]),
            new("IX_DiscussThreads_OrganizationId_CreatedAt", "DiscussThreads", ["OrganizationId", "CreatedAt"]),
            new("IX_DiscussThreads_OrganizationId_IsPinned", "DiscussThreads", ["OrganizationId", "IsPinned"]),
            new("IX_DiscussThreads_OrganizationId_LastActivityAt", "DiscussThreads", ["OrganizationId", "LastActivityAt"]),
            new("IX_DiscussThreads_OrganizationId_UpvoteCount", "DiscussThreads", ["OrganizationId", "UpvoteCount"]),
            new("IX_DiscussThreadTags_OrganizationId_ThreadId_TagId", "DiscussThreadTags", ["OrganizationId", "ThreadId", "TagId"], Unique: true),
            new("IX_DiscussThreadTags_ThreadId", "DiscussThreadTags", ["ThreadId"]),
            new("IX_DiscussVotes_OrganizationId_TargetType_TargetId", "DiscussVotes", ["OrganizationId", "TargetType", "TargetId"]),
            new("IX_DiscussVotes_OrganizationId_UserId_TargetType_TargetId", "DiscussVotes", ["OrganizationId", "UserId", "TargetType", "TargetId"], Unique: true),
            new("IX_Friendships_OrganizationId_AddresseeId", "Friendships", ["OrganizationId", "AddresseeId"]),
            new("IX_Friendships_OrganizationId_RequesterId", "Friendships", ["OrganizationId", "RequesterId"]),
        ],
        [
            new("IX_DiscussThreadTags_ThreadId_TagId", "DiscussThreadTags", ["ThreadId", "TagId"], Unique: true),
            new("IX_DiscussVotes_UserId_TargetType_TargetId", "DiscussVotes", ["UserId", "TargetType", "TargetId"], Unique: true),
        ]);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => throw new NotSupportedException("A downgrade requires a verified database restore.");
}
