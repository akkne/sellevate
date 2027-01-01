-- Sellevate.Api / social. Снимок для сверки, без записи в базу.
-- При установке используйте Sellevate.Api --migrate-only и инструкцию переноса.
BEGIN;
SET LOCAL search_path = "social";
DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'social') THEN
        CREATE SCHEMA social;
    END IF;
END $EF$;


CREATE TABLE social."DiscussPhotos" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "OwnerType" integer NOT NULL,
    "OwnerId" uuid NOT NULL,
    "ObjectKey" character varying(512) NOT NULL,
    "ContentType" character varying(100) NOT NULL,
    "OrderIndex" integer NOT NULL,
    "SizeBytes" bigint NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_DiscussPhotos" PRIMARY KEY ("Id")
);


CREATE TABLE social."DiscussTags" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid,
    "Slug" character varying(60) NOT NULL,
    "Name" character varying(60) NOT NULL,
    "IsCurated" boolean NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_DiscussTags" PRIMARY KEY ("Id")
);


CREATE TABLE social."DiscussThreads" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "AuthorId" uuid NOT NULL,
    "Title" character varying(300) NOT NULL,
    "Body" character varying(20000) NOT NULL,
    "UpvoteCount" integer NOT NULL,
    "ReplyCount" integer NOT NULL,
    "ViewCount" integer NOT NULL,
    "AcceptedReplyId" uuid,
    "IsPinned" boolean NOT NULL,
    "IsHot" boolean NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    "LastActivityAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_DiscussThreads" PRIMARY KEY ("Id")
);


CREATE TABLE social."DiscussVotes" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "TargetType" integer NOT NULL,
    "TargetId" uuid NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_DiscussVotes" PRIMARY KEY ("Id")
);


CREATE TABLE social."Friendships" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "RequesterId" uuid NOT NULL,
    "AddresseeId" uuid NOT NULL,
    "Status" integer NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "AcceptedAt" timestamp with time zone,
    "CanonicalLowId" uuid GENERATED ALWAYS AS (LEAST("RequesterId", "AddresseeId")) STORED NOT NULL,
    "CanonicalHighId" uuid GENERATED ALWAYS AS (GREATEST("RequesterId", "AddresseeId")) STORED NOT NULL,
    CONSTRAINT "PK_Friendships" PRIMARY KEY ("Id"),
    CONSTRAINT "CK_Friendships_NoSelfFriendship" CHECK ("RequesterId" != "AddresseeId")
);


CREATE TABLE social."UserReplicas" (
    "UserId" uuid NOT NULL,
    "Email" character varying(320) NOT NULL,
    "DisplayName" character varying(200) NOT NULL,
    "AvatarKey" text,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_UserReplicas" PRIMARY KEY ("UserId")
);


CREATE TABLE social."DiscussReplies" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "ThreadId" uuid NOT NULL,
    "AuthorId" uuid NOT NULL,
    "Body" character varying(20000) NOT NULL,
    "UpvoteCount" integer NOT NULL,
    "IsAccepted" boolean NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_DiscussReplies" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_DiscussReplies_DiscussThreads_ThreadId" FOREIGN KEY ("ThreadId") REFERENCES social."DiscussThreads" ("Id") ON DELETE CASCADE
);


CREATE TABLE social."DiscussThreadTags" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "ThreadId" uuid NOT NULL,
    "TagId" uuid NOT NULL,
    CONSTRAINT "PK_DiscussThreadTags" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_DiscussThreadTags_DiscussTags_TagId" FOREIGN KEY ("TagId") REFERENCES social."DiscussTags" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_DiscussThreadTags_DiscussThreads_ThreadId" FOREIGN KEY ("ThreadId") REFERENCES social."DiscussThreads" ("Id") ON DELETE CASCADE
);


CREATE INDEX "IX_DiscussPhotos_OrganizationId_OwnerType_OwnerId_OrderIndex" ON social."DiscussPhotos" ("OrganizationId", "OwnerType", "OwnerId", "OrderIndex");


CREATE INDEX "IX_DiscussReplies_OrganizationId_AuthorId" ON social."DiscussReplies" ("OrganizationId", "AuthorId");


CREATE INDEX "IX_DiscussReplies_OrganizationId_ThreadId_CreatedAt" ON social."DiscussReplies" ("OrganizationId", "ThreadId", "CreatedAt");


CREATE INDEX "IX_DiscussReplies_ThreadId" ON social."DiscussReplies" ("ThreadId");


CREATE INDEX "IX_DiscussTags_OrganizationId_IsCurated" ON social."DiscussTags" ("OrganizationId", "IsCurated");


CREATE UNIQUE INDEX "IX_DiscussTags_OrganizationId_Slug" ON social."DiscussTags" ("OrganizationId", "Slug");


CREATE UNIQUE INDEX "IX_DiscussTags_Slug_Global" ON social."DiscussTags" ("Slug") WHERE "OrganizationId" IS NULL;


CREATE INDEX "IX_DiscussThreads_OrganizationId_AuthorId" ON social."DiscussThreads" ("OrganizationId", "AuthorId");


CREATE INDEX "IX_DiscussThreads_OrganizationId_CreatedAt" ON social."DiscussThreads" ("OrganizationId", "CreatedAt");


CREATE INDEX "IX_DiscussThreads_OrganizationId_IsPinned" ON social."DiscussThreads" ("OrganizationId", "IsPinned");


CREATE INDEX "IX_DiscussThreads_OrganizationId_LastActivityAt" ON social."DiscussThreads" ("OrganizationId", "LastActivityAt");


CREATE INDEX "IX_DiscussThreads_OrganizationId_UpvoteCount" ON social."DiscussThreads" ("OrganizationId", "UpvoteCount");


CREATE UNIQUE INDEX "IX_DiscussThreadTags_OrganizationId_ThreadId_TagId" ON social."DiscussThreadTags" ("OrganizationId", "ThreadId", "TagId");


CREATE INDEX "IX_DiscussThreadTags_TagId" ON social."DiscussThreadTags" ("TagId");


CREATE INDEX "IX_DiscussThreadTags_ThreadId" ON social."DiscussThreadTags" ("ThreadId");


CREATE INDEX "IX_DiscussVotes_OrganizationId_TargetType_TargetId" ON social."DiscussVotes" ("OrganizationId", "TargetType", "TargetId");


CREATE UNIQUE INDEX "IX_DiscussVotes_OrganizationId_UserId_TargetType_TargetId" ON social."DiscussVotes" ("OrganizationId", "UserId", "TargetType", "TargetId");


CREATE UNIQUE INDEX "IX_Friendships_CanonicalPair" ON social."Friendships" ("OrganizationId", "CanonicalLowId", "CanonicalHighId");


CREATE INDEX "IX_Friendships_OrganizationId_AddresseeId" ON social."Friendships" ("OrganizationId", "AddresseeId");


CREATE INDEX "IX_Friendships_OrganizationId_RequesterId" ON social."Friendships" ("OrganizationId", "RequesterId");


CREATE UNIQUE INDEX "IX_Friendships_OrganizationId_RequesterId_AddresseeId" ON social."Friendships" ("OrganizationId", "RequesterId", "AddresseeId");

-- История EF в этой схеме
DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'social') THEN
        CREATE SCHEMA social;
    END IF;
END $EF$;
CREATE TABLE social."__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);
-- 20260620223318_InitialSocialSchema
-- 20260621000000_FriendshipCanonicalPair
-- 20260816081204_AddOrganizationId
-- 20260816113615_RefreshTenantPoliciesForPlatformStaff
-- 20261204193843_RecoverPersonalFriendRequests
-- 20270101131741_ModuleSchema

ALTER TABLE "DiscussPhotos" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "DiscussPhotos" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "DiscussPhotos_tenant_isolation" ON "DiscussPhotos";

CREATE POLICY "DiscussPhotos_tenant_isolation" ON "DiscussPhotos"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "DiscussReplies" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "DiscussReplies" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "DiscussReplies_tenant_isolation" ON "DiscussReplies";

CREATE POLICY "DiscussReplies_tenant_isolation" ON "DiscussReplies"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "DiscussTags" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "DiscussTags" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "DiscussTags_tenant_isolation" ON "DiscussTags";

CREATE POLICY "DiscussTags_tenant_isolation" ON "DiscussTags"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "DiscussThreadTags" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "DiscussThreadTags" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "DiscussThreadTags_tenant_isolation" ON "DiscussThreadTags";

CREATE POLICY "DiscussThreadTags_tenant_isolation" ON "DiscussThreadTags"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "DiscussThreads" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "DiscussThreads" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "DiscussThreads_tenant_isolation" ON "DiscussThreads";

CREATE POLICY "DiscussThreads_tenant_isolation" ON "DiscussThreads"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "DiscussVotes" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "DiscussVotes" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "DiscussVotes_tenant_isolation" ON "DiscussVotes";

CREATE POLICY "DiscussVotes_tenant_isolation" ON "DiscussVotes"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "Friendships" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Friendships" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Friendships_tenant_isolation" ON "Friendships";

CREATE POLICY "Friendships_tenant_isolation" ON "Friendships"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);
ROLLBACK;
