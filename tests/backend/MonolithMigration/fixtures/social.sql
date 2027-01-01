CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

START TRANSACTION;
CREATE TABLE "DiscussPhotos" (
    "Id" uuid NOT NULL,
    "OwnerType" integer NOT NULL,
    "OwnerId" uuid NOT NULL,
    "ObjectKey" character varying(512) NOT NULL,
    "ContentType" character varying(100) NOT NULL,
    "OrderIndex" integer NOT NULL,
    "SizeBytes" bigint NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_DiscussPhotos" PRIMARY KEY ("Id")
);

CREATE TABLE "DiscussTags" (
    "Id" uuid NOT NULL,
    "Slug" character varying(60) NOT NULL,
    "Name" character varying(60) NOT NULL,
    "IsCurated" boolean NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_DiscussTags" PRIMARY KEY ("Id")
);

CREATE TABLE "DiscussThreads" (
    "Id" uuid NOT NULL,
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

CREATE TABLE "DiscussVotes" (
    "Id" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "TargetType" integer NOT NULL,
    "TargetId" uuid NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_DiscussVotes" PRIMARY KEY ("Id")
);

CREATE TABLE "Friendships" (
    "Id" uuid NOT NULL,
    "RequesterId" uuid NOT NULL,
    "AddresseeId" uuid NOT NULL,
    "Status" integer NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "AcceptedAt" timestamp with time zone,
    CONSTRAINT "PK_Friendships" PRIMARY KEY ("Id"),
    CONSTRAINT "CK_Friendships_NoSelfFriendship" CHECK ("RequesterId" != "AddresseeId")
);

CREATE TABLE "UserReplicas" (
    "UserId" uuid NOT NULL,
    "Email" character varying(320) NOT NULL,
    "DisplayName" character varying(200) NOT NULL,
    "AvatarKey" text,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_UserReplicas" PRIMARY KEY ("UserId")
);

CREATE TABLE "DiscussReplies" (
    "Id" uuid NOT NULL,
    "ThreadId" uuid NOT NULL,
    "AuthorId" uuid NOT NULL,
    "Body" character varying(20000) NOT NULL,
    "UpvoteCount" integer NOT NULL,
    "IsAccepted" boolean NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_DiscussReplies" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_DiscussReplies_DiscussThreads_ThreadId" FOREIGN KEY ("ThreadId") REFERENCES "DiscussThreads" ("Id") ON DELETE CASCADE
);

CREATE TABLE "DiscussThreadTags" (
    "Id" uuid NOT NULL,
    "ThreadId" uuid NOT NULL,
    "TagId" uuid NOT NULL,
    CONSTRAINT "PK_DiscussThreadTags" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_DiscussThreadTags_DiscussTags_TagId" FOREIGN KEY ("TagId") REFERENCES "DiscussTags" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_DiscussThreadTags_DiscussThreads_ThreadId" FOREIGN KEY ("ThreadId") REFERENCES "DiscussThreads" ("Id") ON DELETE CASCADE
);

CREATE INDEX "IX_DiscussPhotos_OwnerType_OwnerId_OrderIndex" ON "DiscussPhotos" ("OwnerType", "OwnerId", "OrderIndex");

CREATE INDEX "IX_DiscussReplies_AuthorId" ON "DiscussReplies" ("AuthorId");

CREATE INDEX "IX_DiscussReplies_ThreadId_CreatedAt" ON "DiscussReplies" ("ThreadId", "CreatedAt");

CREATE INDEX "IX_DiscussTags_IsCurated" ON "DiscussTags" ("IsCurated");

CREATE UNIQUE INDEX "IX_DiscussTags_Slug" ON "DiscussTags" ("Slug");

CREATE INDEX "IX_DiscussThreads_AuthorId" ON "DiscussThreads" ("AuthorId");

CREATE INDEX "IX_DiscussThreads_CreatedAt" ON "DiscussThreads" ("CreatedAt");

CREATE INDEX "IX_DiscussThreads_IsPinned" ON "DiscussThreads" ("IsPinned");

CREATE INDEX "IX_DiscussThreads_LastActivityAt" ON "DiscussThreads" ("LastActivityAt");

CREATE INDEX "IX_DiscussThreads_UpvoteCount" ON "DiscussThreads" ("UpvoteCount");

CREATE INDEX "IX_DiscussThreadTags_TagId" ON "DiscussThreadTags" ("TagId");

CREATE UNIQUE INDEX "IX_DiscussThreadTags_ThreadId_TagId" ON "DiscussThreadTags" ("ThreadId", "TagId");

CREATE INDEX "IX_DiscussVotes_TargetType_TargetId" ON "DiscussVotes" ("TargetType", "TargetId");

CREATE UNIQUE INDEX "IX_DiscussVotes_UserId_TargetType_TargetId" ON "DiscussVotes" ("UserId", "TargetType", "TargetId");

CREATE INDEX "IX_Friendships_AddresseeId" ON "Friendships" ("AddresseeId");

CREATE INDEX "IX_Friendships_RequesterId" ON "Friendships" ("RequesterId");

CREATE UNIQUE INDEX "IX_Friendships_RequesterId_AddresseeId" ON "Friendships" ("RequesterId", "AddresseeId");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260620223318_InitialSocialSchema', '9.0.4');

ALTER TABLE "Friendships" ADD "CanonicalLowId" uuid GENERATED ALWAYS AS (LEAST("RequesterId", "AddresseeId")) STORED NOT NULL;

ALTER TABLE "Friendships" ADD "CanonicalHighId" uuid GENERATED ALWAYS AS (GREATEST("RequesterId", "AddresseeId")) STORED NOT NULL;

CREATE UNIQUE INDEX "IX_Friendships_CanonicalPair" ON "Friendships" ("CanonicalLowId", "CanonicalHighId");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260621000000_FriendshipCanonicalPair', '9.0.4');

ALTER TABLE "Friendships" ADD "OrganizationId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';

ALTER TABLE "DiscussThreads" ADD "OrganizationId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';

ALTER TABLE "DiscussReplies" ADD "OrganizationId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';

ALTER TABLE "DiscussVotes" ADD "OrganizationId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';

ALTER TABLE "DiscussThreadTags" ADD "OrganizationId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';

ALTER TABLE "DiscussPhotos" ADD "OrganizationId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';

ALTER TABLE "DiscussTags" ADD "OrganizationId" uuid;

DROP INDEX "IX_DiscussTags_Slug";

CREATE UNIQUE INDEX "IX_DiscussTags_OrganizationId_Slug" ON "DiscussTags" ("OrganizationId", "Slug");

CREATE UNIQUE INDEX "IX_DiscussTags_Slug_Global" ON "DiscussTags" ("Slug") WHERE "OrganizationId" IS NULL;

DROP INDEX "IX_Friendships_RequesterId_AddresseeId";

CREATE UNIQUE INDEX "IX_Friendships_OrganizationId_RequesterId_AddresseeId" ON "Friendships" ("OrganizationId", "RequesterId", "AddresseeId");

DROP INDEX "IX_Friendships_CanonicalPair";

CREATE UNIQUE INDEX "IX_Friendships_CanonicalPair" ON "Friendships" ("OrganizationId", "CanonicalLowId", "CanonicalHighId");

ALTER TABLE "Friendships" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Friendships" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Friendships_tenant_isolation" ON "Friendships";

CREATE POLICY "Friendships_tenant_isolation" ON "Friendships"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "DiscussThreads" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "DiscussThreads" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "DiscussThreads_tenant_isolation" ON "DiscussThreads";

CREATE POLICY "DiscussThreads_tenant_isolation" ON "DiscussThreads"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "DiscussReplies" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "DiscussReplies" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "DiscussReplies_tenant_isolation" ON "DiscussReplies";

CREATE POLICY "DiscussReplies_tenant_isolation" ON "DiscussReplies"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "DiscussVotes" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "DiscussVotes" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "DiscussVotes_tenant_isolation" ON "DiscussVotes";

CREATE POLICY "DiscussVotes_tenant_isolation" ON "DiscussVotes"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "DiscussThreadTags" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "DiscussThreadTags" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "DiscussThreadTags_tenant_isolation" ON "DiscussThreadTags";

CREATE POLICY "DiscussThreadTags_tenant_isolation" ON "DiscussThreadTags"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "DiscussPhotos" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "DiscussPhotos" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "DiscussPhotos_tenant_isolation" ON "DiscussPhotos";

CREATE POLICY "DiscussPhotos_tenant_isolation" ON "DiscussPhotos"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "DiscussTags" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "DiscussTags" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "DiscussTags_tenant_isolation" ON "DiscussTags";

CREATE POLICY "DiscussTags_tenant_isolation" ON "DiscussTags"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260816081204_AddOrganizationId', '9.0.4');

ALTER TABLE "Friendships" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Friendships" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Friendships_tenant_isolation" ON "Friendships";

CREATE POLICY "Friendships_tenant_isolation" ON "Friendships"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "DiscussThreads" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "DiscussThreads" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "DiscussThreads_tenant_isolation" ON "DiscussThreads";

CREATE POLICY "DiscussThreads_tenant_isolation" ON "DiscussThreads"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "DiscussReplies" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "DiscussReplies" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "DiscussReplies_tenant_isolation" ON "DiscussReplies";

CREATE POLICY "DiscussReplies_tenant_isolation" ON "DiscussReplies"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "DiscussVotes" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "DiscussVotes" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "DiscussVotes_tenant_isolation" ON "DiscussVotes";

CREATE POLICY "DiscussVotes_tenant_isolation" ON "DiscussVotes"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "DiscussThreadTags" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "DiscussThreadTags" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "DiscussThreadTags_tenant_isolation" ON "DiscussThreadTags";

CREATE POLICY "DiscussThreadTags_tenant_isolation" ON "DiscussThreadTags"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "DiscussPhotos" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "DiscussPhotos" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "DiscussPhotos_tenant_isolation" ON "DiscussPhotos";

CREATE POLICY "DiscussPhotos_tenant_isolation" ON "DiscussPhotos"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "DiscussTags" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "DiscussTags" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "DiscussTags_tenant_isolation" ON "DiscussTags";

CREATE POLICY "DiscussTags_tenant_isolation" ON "DiscussTags"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260816113615_RefreshTenantPoliciesForPlatformStaff', '9.0.4');

SET LOCAL app.platform_mode = 'on';
SET LOCAL app.organization_id = '00000000-0000-8000-8000-000000000001';
WITH pending AS (
    SELECT DISTINCT ON ("CanonicalLowId", "CanonicalHighId") "Id", "CanonicalLowId", "CanonicalHighId"
    FROM "Friendships"
    WHERE "OrganizationId" = "RequesterId" AND "Status" = 0
    ORDER BY "CanonicalLowId", "CanonicalHighId", "CreatedAt", "Id"
)
UPDATE "Friendships" AS friendship
SET "OrganizationId" = '00000000-0000-8000-8000-000000000001'
FROM pending
WHERE friendship."Id" = pending."Id" AND NOT EXISTS (
    SELECT 1 FROM "Friendships" AS existing
    WHERE existing."OrganizationId" = '00000000-0000-8000-8000-000000000001'
      AND existing."CanonicalLowId" = pending."CanonicalLowId"
      AND existing."CanonicalHighId" = pending."CanonicalHighId"
);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261204193843_RecoverPersonalFriendRequests', '9.0.4');

COMMIT;
