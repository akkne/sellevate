-- Sellevate.Api / organization. Снимок для сверки, без записи в базу.
-- При установке используйте Sellevate.Api --migrate-only и инструкцию переноса.
BEGIN;
SET LOCAL search_path = "organization";
DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'organization') THEN
        CREATE SCHEMA organization;
    END IF;
END $EF$;


CREATE TABLE organization."DemoRequests" (
    "Id" uuid NOT NULL,
    "FullName" character varying(120) NOT NULL,
    "WorkEmail" character varying(200) NOT NULL,
    "Phone" character varying(40) NOT NULL,
    "CompanyName" character varying(200) NOT NULL,
    "JobTitle" character varying(120),
    "SalesTeamSize" character varying(32) NOT NULL,
    "Comment" character varying(2000),
    "Status" character varying(32) NOT NULL DEFAULT 'New',
    "ConsentGivenAt" timestamp with time zone NOT NULL,
    "MarketingConsentGivenAt" timestamp with time zone,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    "OrganizationId" uuid,
    "ProvisioningState" character varying(32) NOT NULL DEFAULT 'NotProvisioned',
    "BootstrapInviteId" uuid,
    "BootstrapAdminEmail" character varying(200),
    "ProvisionedAt" timestamp with time zone,
    CONSTRAINT "PK_DemoRequests" PRIMARY KEY ("Id")
);


CREATE TABLE organization."OrganizationProfiles" (
    "OrganizationId" uuid NOT NULL,
    "Product" text,
    "Icp" text,
    "ObjectionsJson" jsonb NOT NULL DEFAULT '[]',
    "ScriptJson" jsonb NOT NULL DEFAULT '[]',
    "Tone" text,
    "GlossaryJson" jsonb NOT NULL DEFAULT '{}',
    "BannedClaimsJson" jsonb NOT NULL DEFAULT '[]',
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_OrganizationProfiles" PRIMARY KEY ("OrganizationId")
);


CREATE TABLE organization."Organizations" (
    "Id" uuid NOT NULL,
    "Name" character varying(200) NOT NULL,
    "Slug" character varying(120) NOT NULL,
    "Status" character varying(32) NOT NULL DEFAULT 'Active',
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_Organizations" PRIMARY KEY ("Id")
);


CREATE INDEX "IX_DemoRequests_CreatedAt" ON organization."DemoRequests" ("CreatedAt" DESC);


CREATE UNIQUE INDEX "IX_DemoRequests_OrganizationId" ON organization."DemoRequests" ("OrganizationId") WHERE "OrganizationId" IS NOT NULL;


CREATE INDEX "IX_DemoRequests_WorkEmail" ON organization."DemoRequests" ("WorkEmail");


CREATE UNIQUE INDEX "IX_Organizations_Slug" ON organization."Organizations" ("Slug");

-- История EF в этой схеме
DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'organization') THEN
        CREATE SCHEMA organization;
    END IF;
END $EF$;
CREATE TABLE organization."__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);
-- 20260814212337_InitialOrganizationSchema
-- 20260816113619_RefreshTenantPoliciesForPlatformStaff
-- 20260819223716_AddDemoRequests
-- 20260819224300_AddDemoRequestMarketingConsent
-- 20260820082944_MakeDemoRequestPhoneRequired
-- 20260820091232_AddDemoRequestProvisioning
-- 20270101133226_ModuleSchema

ALTER TABLE "OrganizationProfiles" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "OrganizationProfiles" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "OrganizationProfiles_tenant_isolation" ON "OrganizationProfiles";

CREATE POLICY "OrganizationProfiles_tenant_isolation" ON "OrganizationProfiles"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);
ROLLBACK;
