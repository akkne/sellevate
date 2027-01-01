-- Compatibility entry point for LearningTenantIsolationIntegrationTests only.
-- ModuleSchema builds and verifies the indexes. No deployment DDL belongs here.
\set ON_ERROR_STOP on
BEGIN READ ONLY;
SET LOCAL search_path = pg_catalog, pg_temp;

DO $check$
DECLARE
    index_name text;
BEGIN
    IF current_database() <> 'learning_tenancy_integration_test' THEN
        RAISE EXCEPTION 'This check is only for the disposable Learning test database';
    END IF;
    IF NOT EXISTS (SELECT FROM learning."__EFMigrationsHistory" WHERE "MigrationId" = '20270101131615_ModuleSchema')
        OR to_regclass('learning."IX_Skills_IconicName"') IS NOT NULL
        OR to_regclass('learning."IX_Topics_IconicName"') IS NOT NULL
        OR to_regclass('learning."IX_Techniques_Slug"') IS NOT NULL THEN
        RAISE EXCEPTION 'Learning schema or uniqueness rules are out of date';
    END IF;
    FOREACH index_name IN ARRAY ARRAY[
        'IX_Skills_OrganizationId_IconicName', 'IX_Skills_IconicName_Global',
        'IX_Topics_OrganizationId_IconicName', 'IX_Topics_IconicName_Global',
        'IX_Techniques_OrganizationId_Slug', 'IX_Techniques_Slug_Global',
        'IX_UserTechniqueProgress_OrganizationId_UserId_TechniqueId'
    ] LOOP
        IF NOT EXISTS (
            SELECT FROM pg_index
            WHERE indexrelid = to_regclass(format('learning.%I', index_name))
                AND indisunique AND indisvalid AND indisready AND indislive
        ) THEN
            RAISE EXCEPTION 'Missing or invalid Learning index %', index_name;
        END IF;
    END LOOP;
END
$check$;
ROLLBACK;
