-- Sellevate.Api / ai. Снимок для сверки, без записи в базу.
-- При установке используйте Sellevate.Api --migrate-only и инструкцию переноса.
BEGIN;
SET LOCAL search_path = "ai";
DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'ai') THEN
        CREATE SCHEMA ai;
    END IF;
END $EF$;


CREATE TABLE ai."AiUsageRecords" (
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


CREATE TABLE ai."DialogBundles" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid,
    "SkillId" uuid NOT NULL,
    "Title" character varying(200) NOT NULL,
    "Description" character varying(1000) NOT NULL,
    "IconEmoji" character varying(10) NOT NULL,
    "SortOrder" integer NOT NULL,
    "IsActive" boolean NOT NULL,
    "IsHidden" boolean NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_DialogBundles" PRIMARY KEY ("Id")
);


CREATE TABLE ai."OrganizationProfileReplicas" (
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


CREATE TABLE ai."OrganizationQuotas" (
    "OrganizationId" uuid NOT NULL,
    "VoiceDailyLimitMinutes" integer,
    "VoiceMonthlyLimitMinutes" integer,
    "LlmMonthlyTokenLimit" bigint,
    "BatchReservePercent" integer,
    "Note" character varying(1000),
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_OrganizationQuotas" PRIMARY KEY ("OrganizationId")
);


CREATE TABLE ai."UserReplicas" (
    "UserId" uuid NOT NULL,
    "Email" character varying(320) NOT NULL,
    "DisplayName" character varying(200) NOT NULL,
    "AvatarKey" text,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_UserReplicas" PRIMARY KEY ("UserId")
);


CREATE TABLE ai."DialogModes" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid,
    "ParentModeId" uuid,
    "BaseContentHash" character varying(64),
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
    CONSTRAINT "FK_DialogModes_DialogBundles_BundleId" FOREIGN KEY ("BundleId") REFERENCES ai."DialogBundles" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_DialogModes_DialogModes_ParentModeId" FOREIGN KEY ("ParentModeId") REFERENCES ai."DialogModes" ("Id") ON DELETE RESTRICT
);


CREATE INDEX "IX_DialogBundles_OrganizationId_SortOrder" ON ai."DialogBundles" ("OrganizationId", "SortOrder");


CREATE INDEX "IX_DialogBundles_SkillId" ON ai."DialogBundles" ("SkillId");


CREATE INDEX "IX_DialogBundles_SortOrder" ON ai."DialogBundles" ("SortOrder");


CREATE INDEX "IX_DialogModes_BundleId" ON ai."DialogModes" ("BundleId");


CREATE UNIQUE INDEX "IX_DialogModes_BundleId_Key_Global" ON ai."DialogModes" ("BundleId", "Key") WHERE "OrganizationId" IS NULL;


CREATE UNIQUE INDEX "IX_DialogModes_OrganizationId_BundleId_Key" ON ai."DialogModes" ("OrganizationId", "BundleId", "Key") WHERE "OrganizationId" IS NOT NULL;


CREATE INDEX "IX_DialogModes_ParentModeId" ON ai."DialogModes" ("ParentModeId");

-- История EF в этой схеме
DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'ai') THEN
        CREATE SCHEMA ai;
    END IF;
END $EF$;
CREATE TABLE ai."__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);
-- 20260620204359_InitialAiSchema
-- 20260709132312_AddDialogBundleIsHidden
-- 20260815154837_AddOrganizationId
-- 20260816113608_RefreshTenantPoliciesForPlatformStaff
-- 20260817212444_AddDialogModeOverrides
-- 20260817215820_AddOrganizationProfileReplica
-- 20260818043308_AddOrganizationQuotas
-- 20270101131057_ModuleSchema

ALTER TABLE "AiUsageRecords" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "AiUsageRecords" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "AiUsageRecords_tenant_isolation" ON "AiUsageRecords";

CREATE POLICY "AiUsageRecords_tenant_isolation" ON "AiUsageRecords"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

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

ALTER TABLE "OrganizationProfileReplicas" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "OrganizationProfileReplicas" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "OrganizationProfileReplicas_tenant_isolation" ON "OrganizationProfileReplicas";

CREATE POLICY "OrganizationProfileReplicas_tenant_isolation" ON "OrganizationProfileReplicas"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "OrganizationQuotas" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "OrganizationQuotas" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "OrganizationQuotas_tenant_isolation" ON "OrganizationQuotas";

CREATE POLICY "OrganizationQuotas_tenant_isolation" ON "OrganizationQuotas"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);
ROLLBACK;
