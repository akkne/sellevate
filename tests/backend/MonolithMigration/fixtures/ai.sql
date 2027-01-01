CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

START TRANSACTION;
CREATE TABLE "DialogBundles" (
    "Id" uuid NOT NULL,
    "SkillId" uuid NOT NULL,
    "Title" character varying(200) NOT NULL,
    "Description" character varying(1000) NOT NULL,
    "IconEmoji" character varying(10) NOT NULL,
    "SortOrder" integer NOT NULL,
    "IsActive" boolean NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_DialogBundles" PRIMARY KEY ("Id")
);

CREATE TABLE "UserReplicas" (
    "UserId" uuid NOT NULL,
    "Email" character varying(320) NOT NULL,
    "DisplayName" character varying(200) NOT NULL,
    "AvatarKey" text,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_UserReplicas" PRIMARY KEY ("UserId")
);

CREATE TABLE "DialogModes" (
    "Id" uuid NOT NULL,
    "BundleId" uuid NOT NULL,
    "Key" character varying(100) NOT NULL,
    "Title" character varying(200) NOT NULL,
    "Description" character varying(1000) NOT NULL,
    "ChatSystemPrompt" text NOT NULL,
    "FeedbackSystemPrompt" text NOT NULL,
    "SortOrder" integer NOT NULL,
    "IsActive" boolean NOT NULL,
    "VoiceEnabled" boolean NOT NULL,
    "VoiceId" text,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_DialogModes" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_DialogModes_DialogBundles_BundleId" FOREIGN KEY ("BundleId") REFERENCES "DialogBundles" ("Id") ON DELETE CASCADE
);

CREATE INDEX "IX_DialogBundles_SkillId" ON "DialogBundles" ("SkillId");

CREATE INDEX "IX_DialogBundles_SortOrder" ON "DialogBundles" ("SortOrder");

CREATE INDEX "IX_DialogModes_BundleId" ON "DialogModes" ("BundleId");

CREATE UNIQUE INDEX "IX_DialogModes_BundleId_Key" ON "DialogModes" ("BundleId", "Key");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260620204359_InitialAiSchema', '9.0.4');

ALTER TABLE "DialogBundles" ADD "IsHidden" boolean NOT NULL DEFAULT FALSE;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260709132312_AddDialogBundleIsHidden', '9.0.4');

ALTER TABLE "DialogModes" ADD "OrganizationId" uuid;

ALTER TABLE "DialogBundles" ADD "OrganizationId" uuid;

ALTER TABLE "DialogBundles" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "DialogBundles" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "DialogBundles_tenant_isolation" ON "DialogBundles";

CREATE POLICY "DialogBundles_tenant_isolation" ON "DialogBundles"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "DialogModes" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "DialogModes" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "DialogModes_tenant_isolation" ON "DialogModes";

CREATE POLICY "DialogModes_tenant_isolation" ON "DialogModes"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260815154837_AddOrganizationId', '9.0.4');

ALTER TABLE "DialogBundles" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "DialogBundles" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "DialogBundles_tenant_isolation" ON "DialogBundles";

CREATE POLICY "DialogBundles_tenant_isolation" ON "DialogBundles"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "DialogModes" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "DialogModes" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "DialogModes_tenant_isolation" ON "DialogModes";

CREATE POLICY "DialogModes_tenant_isolation" ON "DialogModes"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260816113608_RefreshTenantPoliciesForPlatformStaff', '9.0.4');

ALTER TABLE "DialogModes" ADD "BaseContentHash" character varying(64);

ALTER TABLE "DialogModes" ADD "ParentModeId" uuid;

CREATE INDEX "IX_DialogModes_ParentModeId" ON "DialogModes" ("ParentModeId");

ALTER TABLE "DialogModes" ADD CONSTRAINT "FK_DialogModes_DialogModes_ParentModeId" FOREIGN KEY ("ParentModeId") REFERENCES "DialogModes" ("Id") ON DELETE RESTRICT;

ALTER TABLE "DialogModes"
    ADD CONSTRAINT "CK_DialogModes_OverrideHasOwner"
    CHECK ("ParentModeId" IS NULL OR "OrganizationId" IS NOT NULL);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260817212444_AddDialogModeOverrides', '9.0.4');

CREATE TABLE "OrganizationProfileReplicas" (
    "OrganizationId" uuid NOT NULL,
    "Product" text,
    "Icp" text,
    "Tone" text,
    "ObjectionsJson" jsonb NOT NULL DEFAULT '[]',
    "ScriptJson" jsonb NOT NULL DEFAULT '[]',
    "GlossaryJson" jsonb NOT NULL DEFAULT '{}',
    "BannedClaimsJson" jsonb NOT NULL DEFAULT '[]',
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_OrganizationProfileReplicas" PRIMARY KEY ("OrganizationId")
);

ALTER TABLE "OrganizationProfileReplicas" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "OrganizationProfileReplicas" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "OrganizationProfileReplicas_tenant_isolation" ON "OrganizationProfileReplicas";

CREATE POLICY "OrganizationProfileReplicas_tenant_isolation" ON "OrganizationProfileReplicas"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260817215820_AddOrganizationProfileReplica', '9.0.4');

CREATE TABLE "AiUsageRecords" (
    "OrganizationId" uuid NOT NULL,
    "PeriodKey" character varying(7) NOT NULL,
    "Model" character varying(128) NOT NULL,
    "Kind" character varying(16) NOT NULL,
    "PromptTokens" bigint NOT NULL,
    "CompletionTokens" bigint NOT NULL,
    "CallCount" bigint NOT NULL,
    "EstimatedCallCount" bigint NOT NULL,
    "SpeechCharacters" bigint NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_AiUsageRecords" PRIMARY KEY ("OrganizationId", "PeriodKey", "Model")
);

CREATE TABLE "OrganizationQuotas" (
    "OrganizationId" uuid NOT NULL,
    "VoiceDailyLimitMinutes" integer,
    "VoiceMonthlyLimitMinutes" integer,
    "LlmMonthlyTokenLimit" bigint,
    "BatchReservePercent" integer,
    "Note" character varying(1000),
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_OrganizationQuotas" PRIMARY KEY ("OrganizationId")
);

ALTER TABLE "AiUsageRecords" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "AiUsageRecords" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "AiUsageRecords_tenant_isolation" ON "AiUsageRecords";

CREATE POLICY "AiUsageRecords_tenant_isolation" ON "AiUsageRecords"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "OrganizationQuotas" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "OrganizationQuotas" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "OrganizationQuotas_tenant_isolation" ON "OrganizationQuotas";

CREATE POLICY "OrganizationQuotas_tenant_isolation" ON "OrganizationQuotas"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260818043308_AddOrganizationQuotas', '9.0.4');

COMMIT;
