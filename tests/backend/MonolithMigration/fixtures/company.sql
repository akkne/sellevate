CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

START TRANSACTION;
CREATE TABLE "Companies" (
    "Id" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "Name" character varying(200) NOT NULL,
    "Description" character varying(8000) NOT NULL DEFAULT '',
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_Companies" PRIMARY KEY ("Id")
);

CREATE TABLE "CallLogEntries" (
    "Id" uuid NOT NULL,
    "CompanyId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "ContactName" character varying(200) NOT NULL,
    "Subject" character varying(4000) NOT NULL,
    "Outcome" character varying(4000) NOT NULL,
    "OccurredAt" timestamp with time zone NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_CallLogEntries" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_CallLogEntries_Companies_CompanyId" FOREIGN KEY ("CompanyId") REFERENCES "Companies" ("Id") ON DELETE CASCADE
);

CREATE TABLE "PracticeCalls" (
    "Id" uuid NOT NULL,
    "CompanyId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "DialogSessionId" character varying(100) NOT NULL,
    "Goal" character varying(1000) NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_PracticeCalls" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_PracticeCalls_Companies_CompanyId" FOREIGN KEY ("CompanyId") REFERENCES "Companies" ("Id") ON DELETE CASCADE
);

CREATE INDEX "IX_CallLogEntries_CompanyId_OccurredAt" ON "CallLogEntries" ("CompanyId", "OccurredAt" DESC);

CREATE INDEX "IX_Companies_UserId" ON "Companies" ("UserId");

CREATE INDEX "IX_PracticeCalls_CompanyId_CreatedAt" ON "PracticeCalls" ("CompanyId", "CreatedAt" DESC);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260709133501_InitialCompanySchema', '9.0.4');

ALTER TABLE "CallLogEntries" ADD "ContactId" uuid;

CREATE TABLE "CompanyContacts" (
    "Id" uuid NOT NULL,
    "CompanyId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "Name" character varying(200) NOT NULL,
    "Position" character varying(200) NOT NULL DEFAULT '',
    "Notes" character varying(2000) NOT NULL DEFAULT '',
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_CompanyContacts" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_CompanyContacts_Companies_CompanyId" FOREIGN KEY ("CompanyId") REFERENCES "Companies" ("Id") ON DELETE CASCADE
);

CREATE INDEX "IX_CallLogEntries_ContactId" ON "CallLogEntries" ("ContactId");

CREATE INDEX "IX_CompanyContacts_CompanyId_CreatedAt" ON "CompanyContacts" ("CompanyId", "CreatedAt" DESC);

ALTER TABLE "CallLogEntries" ADD CONSTRAINT "FK_CallLogEntries_CompanyContacts_ContactId" FOREIGN KEY ("ContactId") REFERENCES "CompanyContacts" ("Id") ON DELETE SET NULL;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260709205217_AddCompanyContacts', '9.0.4');

ALTER TABLE "Companies" ADD "Status" character varying(32) NOT NULL DEFAULT 'Lead';

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260710114529_AddCompanyStatus', '9.0.4');

ALTER TABLE "Companies" ADD "FollowUpNotifiedAt" timestamp with time zone;

ALTER TABLE "Companies" ADD "NextActionAt" timestamp with time zone;

ALTER TABLE "Companies" ADD "NextActionNote" character varying(2000);

CREATE INDEX "IX_Companies_NextActionAt" ON "Companies" ("NextActionAt") WHERE "NextActionAt" IS NOT NULL;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260710121749_AddCompanyFollowUp', '9.0.4');

ALTER TABLE "Companies" ADD "BriefingContent" text;

ALTER TABLE "Companies" ADD "BriefingGeneratedAt" timestamp with time zone;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260710163208_AddCompanyBriefing', '9.0.4');

CREATE TABLE "CompanyPersonas" (
    "Id" uuid NOT NULL,
    "CompanyId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "Name" character varying(200) NOT NULL,
    "Position" character varying(200) NOT NULL,
    "Personality" character varying(4000) NOT NULL,
    "Difficulty" character varying(16) NOT NULL DEFAULT 'Medium',
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_CompanyPersonas" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_CompanyPersonas_Companies_CompanyId" FOREIGN KEY ("CompanyId") REFERENCES "Companies" ("Id") ON DELETE CASCADE
);

CREATE INDEX "IX_CompanyPersonas_CompanyId_CreatedAt" ON "CompanyPersonas" ("CompanyId", "CreatedAt" DESC);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260710171409_AddCompanyPersonas', '9.0.4');

ALTER TABLE "Companies" ADD "ReadinessGeneratedAt" timestamp with time zone;

ALTER TABLE "Companies" ADD "ReadinessJson" text;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260710175355_AddCompanyReadiness', '9.0.4');

ALTER TABLE "Companies" ADD "ReadinessNoFeedbackUntil" timestamp with time zone;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260711003758_AddCompanyReadinessNoFeedbackCache', '9.0.4');

ALTER TABLE "Companies" ADD "OrganizationId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';

ALTER TABLE "CallLogEntries" ADD "OrganizationId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';

ALTER TABLE "PracticeCalls" ADD "OrganizationId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';

ALTER TABLE "CompanyContacts" ADD "OrganizationId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';

ALTER TABLE "CompanyPersonas" ADD "OrganizationId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';

ALTER TABLE "Companies" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Companies" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Companies_tenant_isolation" ON "Companies";

CREATE POLICY "Companies_tenant_isolation" ON "Companies"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "CallLogEntries" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "CallLogEntries" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "CallLogEntries_tenant_isolation" ON "CallLogEntries";

CREATE POLICY "CallLogEntries_tenant_isolation" ON "CallLogEntries"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "PracticeCalls" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "PracticeCalls" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "PracticeCalls_tenant_isolation" ON "PracticeCalls";

CREATE POLICY "PracticeCalls_tenant_isolation" ON "PracticeCalls"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "CompanyContacts" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "CompanyContacts" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "CompanyContacts_tenant_isolation" ON "CompanyContacts";

CREATE POLICY "CompanyContacts_tenant_isolation" ON "CompanyContacts"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "CompanyPersonas" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "CompanyPersonas" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "CompanyPersonas_tenant_isolation" ON "CompanyPersonas";

CREATE POLICY "CompanyPersonas_tenant_isolation" ON "CompanyPersonas"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260815203733_AddOrganizationId', '9.0.4');

ALTER TABLE "Companies" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Companies" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Companies_tenant_isolation" ON "Companies";

CREATE POLICY "Companies_tenant_isolation" ON "Companies"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "CallLogEntries" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "CallLogEntries" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "CallLogEntries_tenant_isolation" ON "CallLogEntries";

CREATE POLICY "CallLogEntries_tenant_isolation" ON "CallLogEntries"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "PracticeCalls" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "PracticeCalls" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "PracticeCalls_tenant_isolation" ON "PracticeCalls";

CREATE POLICY "PracticeCalls_tenant_isolation" ON "PracticeCalls"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "CompanyContacts" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "CompanyContacts" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "CompanyContacts_tenant_isolation" ON "CompanyContacts";

CREATE POLICY "CompanyContacts_tenant_isolation" ON "CompanyContacts"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "CompanyPersonas" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "CompanyPersonas" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "CompanyPersonas_tenant_isolation" ON "CompanyPersonas";

CREATE POLICY "CompanyPersonas_tenant_isolation" ON "CompanyPersonas"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260816113610_RefreshTenantPoliciesForPlatformStaff', '9.0.4');

COMMIT;
