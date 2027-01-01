-- Sellevate.Api / company. Снимок для сверки, без записи в базу.
-- При установке используйте Sellevate.Api --migrate-only и инструкцию переноса.
BEGIN;
SET LOCAL search_path = "company";
DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'company') THEN
        CREATE SCHEMA company;
    END IF;
END $EF$;


CREATE TABLE company."Companies" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "Name" character varying(200) NOT NULL,
    "Description" character varying(8000) NOT NULL DEFAULT '',
    "Status" character varying(32) NOT NULL DEFAULT 'Lead',
    "NextActionAt" timestamp with time zone,
    "NextActionNote" character varying(2000),
    "FollowUpNotifiedAt" timestamp with time zone,
    "FollowUpClaimId" uuid,
    "FollowUpClaimUntil" timestamp with time zone,
    "BriefingContent" text,
    "BriefingGeneratedAt" timestamp with time zone,
    "ReadinessJson" text,
    "ReadinessGeneratedAt" timestamp with time zone,
    "ReadinessNoFeedbackUntil" timestamp with time zone,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_Companies" PRIMARY KEY ("Id")
);


CREATE TABLE company."CompanyContacts" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "CompanyId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "Name" character varying(200) NOT NULL,
    "Position" character varying(200) NOT NULL DEFAULT '',
    "Notes" character varying(2000) NOT NULL DEFAULT '',
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_CompanyContacts" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_CompanyContacts_Companies_CompanyId" FOREIGN KEY ("CompanyId") REFERENCES company."Companies" ("Id") ON DELETE CASCADE
);


CREATE TABLE company."CompanyPersonas" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "CompanyId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "Name" character varying(200) NOT NULL,
    "Position" character varying(200) NOT NULL,
    "Personality" character varying(4000) NOT NULL,
    "Difficulty" character varying(16) NOT NULL DEFAULT 'Medium',
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_CompanyPersonas" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_CompanyPersonas_Companies_CompanyId" FOREIGN KEY ("CompanyId") REFERENCES company."Companies" ("Id") ON DELETE CASCADE
);


CREATE TABLE company."PracticeCalls" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "CompanyId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "DialogSessionId" character varying(100) NOT NULL,
    "Goal" character varying(1000) NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_PracticeCalls" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_PracticeCalls_Companies_CompanyId" FOREIGN KEY ("CompanyId") REFERENCES company."Companies" ("Id") ON DELETE CASCADE
);


CREATE TABLE company."CallLogEntries" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "CompanyId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "ContactId" uuid,
    "ContactName" character varying(200) NOT NULL,
    "Subject" character varying(4000) NOT NULL,
    "Outcome" character varying(4000) NOT NULL,
    "OccurredAt" timestamp with time zone NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_CallLogEntries" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_CallLogEntries_Companies_CompanyId" FOREIGN KEY ("CompanyId") REFERENCES company."Companies" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_CallLogEntries_CompanyContacts_ContactId" FOREIGN KEY ("ContactId") REFERENCES company."CompanyContacts" ("Id") ON DELETE SET NULL
);


CREATE INDEX "IX_CallLogEntries_CompanyId" ON company."CallLogEntries" ("CompanyId");


CREATE INDEX "IX_CallLogEntries_ContactId" ON company."CallLogEntries" ("ContactId");


CREATE INDEX "IX_CallLogEntries_OrganizationId_CompanyId_OccurredAt" ON company."CallLogEntries" ("OrganizationId", "CompanyId", "OccurredAt" DESC);


CREATE INDEX "IX_CallLogEntries_OrganizationId_UserId" ON company."CallLogEntries" ("OrganizationId", "UserId");


CREATE INDEX "IX_Companies_OrganizationId_NextActionAt" ON company."Companies" ("OrganizationId", "NextActionAt") WHERE "NextActionAt" IS NOT NULL;


CREATE INDEX "IX_Companies_OrganizationId_UserId" ON company."Companies" ("OrganizationId", "UserId");


CREATE INDEX "IX_CompanyContacts_CompanyId" ON company."CompanyContacts" ("CompanyId");


CREATE INDEX "IX_CompanyContacts_OrganizationId_CompanyId_CreatedAt" ON company."CompanyContacts" ("OrganizationId", "CompanyId", "CreatedAt" DESC);


CREATE INDEX "IX_CompanyContacts_OrganizationId_UserId" ON company."CompanyContacts" ("OrganizationId", "UserId");


CREATE INDEX "IX_CompanyPersonas_CompanyId" ON company."CompanyPersonas" ("CompanyId");


CREATE INDEX "IX_CompanyPersonas_OrganizationId_CompanyId_CreatedAt" ON company."CompanyPersonas" ("OrganizationId", "CompanyId", "CreatedAt" DESC);


CREATE INDEX "IX_CompanyPersonas_OrganizationId_UserId" ON company."CompanyPersonas" ("OrganizationId", "UserId");


CREATE INDEX "IX_PracticeCalls_CompanyId" ON company."PracticeCalls" ("CompanyId");


CREATE INDEX "IX_PracticeCalls_OrganizationId_CompanyId_CreatedAt" ON company."PracticeCalls" ("OrganizationId", "CompanyId", "CreatedAt" DESC);


CREATE INDEX "IX_PracticeCalls_OrganizationId_UserId" ON company."PracticeCalls" ("OrganizationId", "UserId");

-- История EF в этой схеме
DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'company') THEN
        CREATE SCHEMA company;
    END IF;
END $EF$;
CREATE TABLE company."__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);
-- 20260709133501_InitialCompanySchema
-- 20260709205217_AddCompanyContacts
-- 20260710114529_AddCompanyStatus
-- 20260710121749_AddCompanyFollowUp
-- 20260710163208_AddCompanyBriefing
-- 20260710171409_AddCompanyPersonas
-- 20260710175355_AddCompanyReadiness
-- 20260711003758_AddCompanyReadinessNoFeedbackCache
-- 20260815203733_AddOrganizationId
-- 20260816113610_RefreshTenantPoliciesForPlatformStaff
-- 20270101133110_ModuleSchema

ALTER TABLE "CallLogEntries" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "CallLogEntries" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "CallLogEntries_tenant_isolation" ON "CallLogEntries";

CREATE POLICY "CallLogEntries_tenant_isolation" ON "CallLogEntries"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "Companies" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Companies" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Companies_tenant_isolation" ON "Companies";

CREATE POLICY "Companies_tenant_isolation" ON "Companies"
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

ALTER TABLE "PracticeCalls" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "PracticeCalls" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "PracticeCalls_tenant_isolation" ON "PracticeCalls";

CREATE POLICY "PracticeCalls_tenant_isolation" ON "PracticeCalls"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);
ROLLBACK;
