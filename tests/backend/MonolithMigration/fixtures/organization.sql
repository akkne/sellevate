CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

START TRANSACTION;
CREATE TABLE "OrganizationProfiles" (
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

CREATE TABLE "Organizations" (
    "Id" uuid NOT NULL,
    "Name" character varying(200) NOT NULL,
    "Slug" character varying(120) NOT NULL,
    "Status" character varying(32) NOT NULL DEFAULT 'Active',
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_Organizations" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX "IX_Organizations_Slug" ON "Organizations" ("Slug");

ALTER TABLE "OrganizationProfiles" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "OrganizationProfiles" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "OrganizationProfiles_tenant_isolation" ON "OrganizationProfiles";

CREATE POLICY "OrganizationProfiles_tenant_isolation" ON "OrganizationProfiles"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260814212337_InitialOrganizationSchema', '9.0.4');

ALTER TABLE "OrganizationProfiles" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "OrganizationProfiles" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "OrganizationProfiles_tenant_isolation" ON "OrganizationProfiles";

CREATE POLICY "OrganizationProfiles_tenant_isolation" ON "OrganizationProfiles"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260816113619_RefreshTenantPoliciesForPlatformStaff', '9.0.4');

CREATE TABLE "DemoRequests" (
    "Id" uuid NOT NULL,
    "FullName" character varying(120) NOT NULL,
    "WorkEmail" character varying(200) NOT NULL,
    "Phone" character varying(40),
    "CompanyName" character varying(200) NOT NULL,
    "JobTitle" character varying(120),
    "SalesTeamSize" character varying(32) NOT NULL,
    "Comment" character varying(2000),
    "Status" character varying(32) NOT NULL DEFAULT 'New',
    "ConsentGivenAt" timestamp with time zone NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_DemoRequests" PRIMARY KEY ("Id")
);

CREATE INDEX "IX_DemoRequests_CreatedAt" ON "DemoRequests" ("CreatedAt" DESC);

CREATE INDEX "IX_DemoRequests_WorkEmail" ON "DemoRequests" ("WorkEmail");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260819223716_AddDemoRequests', '9.0.4');

ALTER TABLE "DemoRequests" ADD "MarketingConsentGivenAt" timestamp with time zone;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260819224300_AddDemoRequestMarketingConsent', '9.0.4');

UPDATE "DemoRequests" SET "Phone" = '' WHERE "Phone" IS NULL;
ALTER TABLE "DemoRequests" ALTER COLUMN "Phone" SET NOT NULL;
ALTER TABLE "DemoRequests" ALTER COLUMN "Phone" SET DEFAULT '';

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260820082944_MakeDemoRequestPhoneRequired', '9.0.4');

ALTER TABLE "DemoRequests" ADD "BootstrapAdminEmail" character varying(200);

ALTER TABLE "DemoRequests" ADD "BootstrapInviteId" uuid;

ALTER TABLE "DemoRequests" ADD "OrganizationId" uuid;

ALTER TABLE "DemoRequests" ADD "ProvisionedAt" timestamp with time zone;

ALTER TABLE "DemoRequests" ADD "ProvisioningState" character varying(32) NOT NULL DEFAULT 'NotProvisioned';

CREATE UNIQUE INDEX "IX_DemoRequests_OrganizationId" ON "DemoRequests" ("OrganizationId") WHERE "OrganizationId" IS NOT NULL;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260820091232_AddDemoRequestProvisioning', '9.0.4');

COMMIT;
