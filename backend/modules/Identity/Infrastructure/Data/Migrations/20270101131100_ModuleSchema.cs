using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sellevate.Identity.Infrastructure.Data.Migrations;

/// <summary>
/// Existing installations import all objects into the module schema before running EF.
/// On an empty installation the historical migrations run directly in that same schema.
/// </summary>
public partial class ModuleSchema : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
        => migrationBuilder.Sql("""
            DO $migration$
            DECLARE
                expected text;
            BEGIN
                IF current_schema IS DISTINCT FROM 'identity' THEN
                    RAISE EXCEPTION 'Expected search_path for the identity module';
                END IF;
                FOREACH expected IN ARRAY ARRAY[
                    'DefaultAvatars',
                    'EmailVerificationCodes',
                    'ImpersonationAuditEntries',
                    'Invites',
                    'Memberships',
                    'OrganizationAuthConfigurations',
                    'OrganizationReplicas',
                    'RefreshTokens',
                    'UserProfiles',
                    'Users'
                ] LOOP
                    IF to_regclass(format('identity.%I', expected)) IS NULL THEN
                        RAISE EXCEPTION 'Missing identity table %', expected;
                    END IF;
                END LOOP;
                -- Only a fresh replay of the historical migrations creates this table.
                -- The transfer script keeps its contents in the original database and full dump.
                IF to_regclass('identity."OutboxMessages"') IS NOT NULL THEN
                    LOCK TABLE identity."OutboxMessages" IN ACCESS EXCLUSIVE MODE;
                    IF EXISTS (SELECT 1 FROM identity."OutboxMessages") THEN
                        RAISE EXCEPTION 'Refusing to discard a nonempty legacy outbox in identity';
                    END IF;
                    DROP TABLE identity."OutboxMessages";
                END IF;
            END
            $migration$;
            """);

    protected override void Down(MigrationBuilder migrationBuilder)
        => throw new NotSupportedException("A downgrade requires a verified database restore.");
}
