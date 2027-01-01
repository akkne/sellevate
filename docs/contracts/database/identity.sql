-- Sellevate.Api / identity. Снимок для сверки, без записи в базу.
-- При установке используйте Sellevate.Api --migrate-only и инструкцию переноса.
BEGIN;
SET LOCAL search_path = "identity";
DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'identity') THEN
        CREATE SCHEMA identity;
    END IF;
END $EF$;


CREATE TABLE identity."DefaultAvatars" (
    "Id" uuid NOT NULL,
    "Index" integer NOT NULL,
    "ObjectKey" text NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_DefaultAvatars" PRIMARY KEY ("Id")
);


CREATE TABLE identity."EmailVerificationCodes" (
    "Id" uuid NOT NULL,
    "Email" text NOT NULL,
    "CodeHash" text NOT NULL,
    "ExpiresAt" timestamp with time zone NOT NULL,
    "AttemptCount" integer NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_EmailVerificationCodes" PRIMARY KEY ("Id")
);


CREATE TABLE identity."ImpersonationAuditEntries" (
    "Id" uuid NOT NULL,
    "ActorUserId" uuid NOT NULL,
    "ActorEmail" character varying(320) NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "OrganizationName" character varying(200) NOT NULL,
    "Reason" character varying(500) NOT NULL,
    "IssuedAt" timestamp with time zone NOT NULL,
    "ExpiresAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_ImpersonationAuditEntries" PRIMARY KEY ("Id")
);


CREATE TABLE identity."Invites" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "Email" character varying(320) NOT NULL,
    "Role" integer NOT NULL,
    "TokenHash" character varying(64) NOT NULL,
    "ExpiresAt" timestamp with time zone NOT NULL,
    "AcceptedAt" timestamp with time zone,
    "RevokedAt" timestamp with time zone,
    "InvitedBy" uuid,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_Invites" PRIMARY KEY ("Id")
);


CREATE TABLE identity."OrganizationAuthConfigurations" (
    "OrganizationId" uuid NOT NULL,
    "Method" character varying(32) NOT NULL,
    "ProviderSettings" jsonb,
    "AllowedEmailDomains" text[] NOT NULL,
    "IsJustInTimeProvisioningEnabled" boolean NOT NULL,
    "SessionLifetime" interval,
    "IsMultiFactorAuthenticationRequired" boolean NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_OrganizationAuthConfigurations" PRIMARY KEY ("OrganizationId")
);


CREATE TABLE identity."OrganizationReplicas" (
    "OrganizationId" uuid NOT NULL,
    "Name" character varying(200) NOT NULL,
    "Slug" character varying(100) NOT NULL,
    "Status" integer NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_OrganizationReplicas" PRIMARY KEY ("OrganizationId")
);


CREATE TABLE identity."UserProfiles" (
    "Id" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "SalesType" text NOT NULL,
    "ExperienceLevel" text NOT NULL,
    "Goal" text NOT NULL,
    "IsOnboardingCompleted" boolean NOT NULL,
    "Persona" text,
    CONSTRAINT "PK_UserProfiles" PRIMARY KEY ("Id")
);


CREATE TABLE identity."Users" (
    "Id" uuid NOT NULL,
    "Nickname" character varying(32),
    "Email" text NOT NULL,
    "PasswordHash" text,
    "DisplayName" text NOT NULL,
    "GoogleId" text,
    "CreatedAt" timestamp with time zone NOT NULL,
    "IsEmailVerified" boolean NOT NULL DEFAULT FALSE,
    "Role" integer NOT NULL,
    "AvatarType" integer NOT NULL DEFAULT 0,
    "AvatarKey" text,
    "DefaultAvatarIndex" integer NOT NULL DEFAULT 0,
    CONSTRAINT "PK_Users" PRIMARY KEY ("Id")
);


CREATE TABLE identity."Memberships" (
    "UserId" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "Role" integer NOT NULL,
    "Status" integer NOT NULL DEFAULT 0,
    "InvitedBy" uuid,
    "JoinedAt" timestamp with time zone NOT NULL,
    "DeactivatedAt" timestamp with time zone,
    CONSTRAINT "PK_Memberships" PRIMARY KEY ("UserId", "OrganizationId"),
    CONSTRAINT "FK_Memberships_Users_UserId" FOREIGN KEY ("UserId") REFERENCES identity."Users" ("Id") ON DELETE CASCADE
);


CREATE TABLE identity."RefreshTokens" (
    "Id" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "Token" text NOT NULL,
    "ExpiresAt" timestamp with time zone NOT NULL,
    "IsRevoked" boolean NOT NULL,
    CONSTRAINT "PK_RefreshTokens" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_RefreshTokens_Users_UserId" FOREIGN KEY ("UserId") REFERENCES identity."Users" ("Id") ON DELETE CASCADE
);


CREATE UNIQUE INDEX "IX_DefaultAvatars_Index" ON identity."DefaultAvatars" ("Index");


CREATE INDEX "IX_EmailVerificationCodes_Email" ON identity."EmailVerificationCodes" ("Email");


CREATE INDEX "IX_ImpersonationAuditEntries_IssuedAt" ON identity."ImpersonationAuditEntries" ("IssuedAt" DESC);


CREATE INDEX "IX_ImpersonationAuditEntries_OrganizationId_IssuedAt" ON identity."ImpersonationAuditEntries" ("OrganizationId", "IssuedAt" DESC);


CREATE INDEX "IX_Invites_OrganizationId_Email" ON identity."Invites" ("OrganizationId", "Email");


CREATE UNIQUE INDEX "IX_Invites_TokenHash" ON identity."Invites" ("TokenHash");


CREATE INDEX "IX_Memberships_OrganizationId" ON identity."Memberships" ("OrganizationId");


CREATE INDEX "IX_OrganizationAuthConfigurations_AllowedEmailDomains" ON identity."OrganizationAuthConfigurations" USING gin ("AllowedEmailDomains");


CREATE UNIQUE INDEX "IX_RefreshTokens_Token" ON identity."RefreshTokens" ("Token");


CREATE INDEX "IX_RefreshTokens_UserId" ON identity."RefreshTokens" ("UserId");


CREATE UNIQUE INDEX "IX_UserProfiles_UserId" ON identity."UserProfiles" ("UserId");


CREATE UNIQUE INDEX "IX_Users_Email" ON identity."Users" ("Email");


CREATE UNIQUE INDEX "IX_Users_Nickname" ON identity."Users" ("Nickname");

-- История EF в этой схеме
DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'identity') THEN
        CREATE SCHEMA identity;
    END IF;
END $EF$;
CREATE TABLE identity."__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);
-- 20260620194554_InitialIdentitySchema
-- 20260621000000_AddUniqueUserEmailIndex
-- 20260621000001_AddUniqueRefreshTokenIndex
-- 20260621103902_AddOutboxMessages
-- 20260814200718_AddOutboxMessageOrganizationId
-- 20260814214315_AddMembership
-- 20260815072851_AddInvite
-- 20260815124030_AddOrganizationAuthConfiguration
-- 20260815130936_AddOrganizationReplicaAndImpersonationAudit
-- 20260816113617_RefreshTenantPoliciesForPlatformStaff
-- 20261204193325_AddFriendNickname
-- 20270101131100_ModuleSchema

ALTER TABLE "Invites" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Invites" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Invites_tenant_isolation" ON "Invites";

CREATE POLICY "Invites_tenant_isolation" ON "Invites"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);
ROLLBACK;
