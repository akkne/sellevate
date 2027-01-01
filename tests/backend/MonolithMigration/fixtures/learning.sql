CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

START TRANSACTION;
CREATE TABLE "DailyQuotes" (
    "Id" uuid NOT NULL,
    "Date" date NOT NULL,
    "Text" text NOT NULL,
    "Author" character varying(120) NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_DailyQuotes" PRIMARY KEY ("Id")
);

CREATE TABLE "ExerciseTypePrompts" (
    "Id" uuid NOT NULL,
    "ExerciseType" text NOT NULL,
    "SystemPrompt" text NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_ExerciseTypePrompts" PRIMARY KEY ("Id")
);

CREATE TABLE "ReferenceMaterials" (
    "Id" uuid NOT NULL,
    "SkillId" uuid NOT NULL,
    "Title" text NOT NULL,
    "MarkdownContent" text NOT NULL,
    "SortOrder" integer NOT NULL,
    "Category" text,
    "Tags" text,
    CONSTRAINT "PK_ReferenceMaterials" PRIMARY KEY ("Id")
);

CREATE TABLE "Skills" (
    "Id" uuid NOT NULL,
    "IconicName" text NOT NULL,
    "OrderInTree" integer NOT NULL,
    "Title" text NOT NULL,
    "Description" text,
    "Stage" text NOT NULL DEFAULT 'general',
    CONSTRAINT "PK_Skills" PRIMARY KEY ("Id")
);

CREATE TABLE "SkillStages" (
    "Id" uuid NOT NULL,
    "Key" character varying(40) NOT NULL,
    "Label" character varying(60) NOT NULL,
    "Accent" character varying(40) NOT NULL,
    "Order" integer NOT NULL,
    CONSTRAINT "PK_SkillStages" PRIMARY KEY ("Id")
);

CREATE TABLE "Techniques" (
    "Id" uuid NOT NULL,
    "Slug" character varying(120) NOT NULL,
    "Name" character varying(200) NOT NULL,
    "Summary" text NOT NULL,
    "Body" text NOT NULL,
    "Tags" text[] NOT NULL,
    "PrimarySkillId" uuid,
    "Difficulty" integer NOT NULL,
    "DialogJson" jsonb,
    "CaseJson" jsonb,
    "SortOrder" integer NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_Techniques" PRIMARY KEY ("Id")
);

CREATE TABLE "UserExerciseAttempts" (
    "Id" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "ExerciseId" uuid NOT NULL,
    "SerializedAnswer" jsonb NOT NULL,
    "IsCorrect" boolean NOT NULL,
    "Score" integer NOT NULL,
    "SerializedAiFeedback" jsonb,
    "AttemptedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_UserExerciseAttempts" PRIMARY KEY ("Id")
);

CREATE TABLE "UserLessonProgressRecords" (
    "Id" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "LessonId" uuid NOT NULL,
    "Status" text NOT NULL,
    "BestScore" integer NOT NULL,
    "CompletedAt" timestamp with time zone,
    CONSTRAINT "PK_UserLessonProgressRecords" PRIMARY KEY ("Id")
);

CREATE TABLE "UserReplicas" (
    "UserId" uuid NOT NULL,
    "Email" character varying(320) NOT NULL,
    "DisplayName" character varying(200) NOT NULL,
    "AvatarKey" text,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_UserReplicas" PRIMARY KEY ("UserId")
);

CREATE TABLE "UserSkillProgressRecords" (
    "Id" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "SkillId" uuid NOT NULL,
    "Status" text NOT NULL,
    "CompletedLessonCount" integer NOT NULL,
    "TotalLessonCount" integer NOT NULL,
    CONSTRAINT "PK_UserSkillProgressRecords" PRIMARY KEY ("Id")
);

CREATE TABLE "UserTechniqueProgress" (
    "Id" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "TechniqueId" uuid NOT NULL,
    "Level" integer NOT NULL,
    "MasteryPercent" integer NOT NULL,
    "PracticeCount" integer NOT NULL,
    "LastPracticedAt" timestamp with time zone,
    "FirstSeenAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_UserTechniqueProgress" PRIMARY KEY ("Id")
);

CREATE TABLE "Topics" (
    "Id" uuid NOT NULL,
    "SkillId" uuid NOT NULL,
    "IconicName" text NOT NULL,
    "OrderInSkill" integer NOT NULL,
    "Title" text NOT NULL,
    CONSTRAINT "PK_Topics" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Topics_Skills_SkillId" FOREIGN KEY ("SkillId") REFERENCES "Skills" ("Id") ON DELETE CASCADE
);

CREATE TABLE "TechniqueCoaches" (
    "Id" uuid NOT NULL,
    "TechniqueId" uuid NOT NULL,
    "AvatarSeed" character varying(64) NOT NULL,
    "Name" character varying(120) NOT NULL,
    "Role" character varying(120) NOT NULL,
    "Quote" text NOT NULL,
    "ChallengesJson" jsonb,
    CONSTRAINT "PK_TechniqueCoaches" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_TechniqueCoaches_Techniques_TechniqueId" FOREIGN KEY ("TechniqueId") REFERENCES "Techniques" ("Id") ON DELETE CASCADE
);

CREATE TABLE "TechniqueSkills" (
    "TechniqueId" uuid NOT NULL,
    "SkillId" uuid NOT NULL,
    CONSTRAINT "PK_TechniqueSkills" PRIMARY KEY ("TechniqueId", "SkillId"),
    CONSTRAINT "FK_TechniqueSkills_Techniques_TechniqueId" FOREIGN KEY ("TechniqueId") REFERENCES "Techniques" ("Id") ON DELETE CASCADE
);

CREATE TABLE "Lessons" (
    "Id" uuid NOT NULL,
    "TopicId" uuid NOT NULL,
    "OrderInTopic" integer NOT NULL,
    "Title" text NOT NULL,
    CONSTRAINT "PK_Lessons" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Lessons_Topics_TopicId" FOREIGN KEY ("TopicId") REFERENCES "Topics" ("Id") ON DELETE CASCADE
);

CREATE TABLE "Exercises" (
    "Id" uuid NOT NULL,
    "LessonId" uuid NOT NULL,
    "Type" text NOT NULL,
    "OrderInLesson" integer NOT NULL,
    "SerializedContent" jsonb NOT NULL,
    "CustomAiPrompt" text,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_Exercises" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Exercises_Lessons_LessonId" FOREIGN KEY ("LessonId") REFERENCES "Lessons" ("Id") ON DELETE CASCADE
);

CREATE UNIQUE INDEX "IX_DailyQuotes_Date" ON "DailyQuotes" ("Date");

CREATE INDEX "IX_Exercises_LessonId_OrderInLesson" ON "Exercises" ("LessonId", "OrderInLesson");

CREATE UNIQUE INDEX "IX_ExerciseTypePrompts_ExerciseType" ON "ExerciseTypePrompts" ("ExerciseType");

CREATE INDEX "IX_Lessons_TopicId_OrderInTopic" ON "Lessons" ("TopicId", "OrderInTopic");

CREATE UNIQUE INDEX "IX_Skills_IconicName" ON "Skills" ("IconicName");

CREATE INDEX "IX_Skills_Stage" ON "Skills" ("Stage");

CREATE UNIQUE INDEX "IX_SkillStages_Key" ON "SkillStages" ("Key");

CREATE UNIQUE INDEX "IX_TechniqueCoaches_TechniqueId" ON "TechniqueCoaches" ("TechniqueId");

CREATE INDEX "IX_Techniques_PrimarySkillId" ON "Techniques" ("PrimarySkillId");

CREATE UNIQUE INDEX "IX_Techniques_Slug" ON "Techniques" ("Slug");

CREATE INDEX "IX_Techniques_SortOrder" ON "Techniques" ("SortOrder");

CREATE INDEX "IX_TechniqueSkills_SkillId" ON "TechniqueSkills" ("SkillId");

CREATE UNIQUE INDEX "IX_Topics_IconicName" ON "Topics" ("IconicName");

CREATE INDEX "IX_Topics_SkillId_OrderInSkill" ON "Topics" ("SkillId", "OrderInSkill");

CREATE INDEX "IX_UserTechniqueProgress_UserId" ON "UserTechniqueProgress" ("UserId");

CREATE UNIQUE INDEX "IX_UserTechniqueProgress_UserId_TechniqueId" ON "UserTechniqueProgress" ("UserId", "TechniqueId");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260620233041_InitialLearningSchema', '9.0.4');

CREATE TABLE "OutboxMessages" (
    "Id" uuid NOT NULL,
    "Topic" character varying(200) NOT NULL,
    "PartitionKey" character varying(200) NOT NULL,
    "Payload" text NOT NULL,
    "OccurredAt" timestamp with time zone NOT NULL,
    "DispatchedAt" timestamp with time zone,
    CONSTRAINT "PK_OutboxMessages" PRIMARY KEY ("Id")
);

CREATE INDEX "IX_OutboxMessages_DispatchedAt" ON "OutboxMessages" ("DispatchedAt");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260621103815_AddOutboxMessages', '9.0.4');

ALTER TABLE "OutboxMessages" ADD "OrganizationId" uuid;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260814200720_AddOutboxMessageOrganizationId', '9.0.4');

ALTER TABLE "UserSkillProgressRecords" ADD "OrganizationId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';

ALTER TABLE "UserSkillProgressRecords" ALTER COLUMN "OrganizationId" DROP DEFAULT;

ALTER TABLE "UserLessonProgressRecords" ADD "OrganizationId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';

ALTER TABLE "UserLessonProgressRecords" ALTER COLUMN "OrganizationId" DROP DEFAULT;

ALTER TABLE "UserExerciseAttempts" ADD "OrganizationId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';

ALTER TABLE "UserExerciseAttempts" ALTER COLUMN "OrganizationId" DROP DEFAULT;

ALTER TABLE "UserTechniqueProgress" ADD "OrganizationId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';

ALTER TABLE "UserTechniqueProgress" ALTER COLUMN "OrganizationId" DROP DEFAULT;

ALTER TABLE "Skills" ADD "OrganizationId" uuid;

ALTER TABLE "Topics" ADD "OrganizationId" uuid;

ALTER TABLE "Lessons" ADD "OrganizationId" uuid;

ALTER TABLE "Exercises" ADD "OrganizationId" uuid;

ALTER TABLE "Techniques" ADD "OrganizationId" uuid;

ALTER TABLE "ReferenceMaterials" ADD "OrganizationId" uuid;

ALTER TABLE "UserSkillProgressRecords" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserSkillProgressRecords" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserSkillProgressRecords_tenant_isolation" ON "UserSkillProgressRecords";

CREATE POLICY "UserSkillProgressRecords_tenant_isolation" ON "UserSkillProgressRecords"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "UserLessonProgressRecords" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserLessonProgressRecords" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserLessonProgressRecords_tenant_isolation" ON "UserLessonProgressRecords";

CREATE POLICY "UserLessonProgressRecords_tenant_isolation" ON "UserLessonProgressRecords"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "UserExerciseAttempts" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserExerciseAttempts" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserExerciseAttempts_tenant_isolation" ON "UserExerciseAttempts";

CREATE POLICY "UserExerciseAttempts_tenant_isolation" ON "UserExerciseAttempts"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "UserTechniqueProgress" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserTechniqueProgress" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserTechniqueProgress_tenant_isolation" ON "UserTechniqueProgress";

CREATE POLICY "UserTechniqueProgress_tenant_isolation" ON "UserTechniqueProgress"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "Skills" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Skills" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Skills_tenant_isolation" ON "Skills";

CREATE POLICY "Skills_tenant_isolation" ON "Skills"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "Topics" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Topics" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Topics_tenant_isolation" ON "Topics";

CREATE POLICY "Topics_tenant_isolation" ON "Topics"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "Lessons" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Lessons" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Lessons_tenant_isolation" ON "Lessons";

CREATE POLICY "Lessons_tenant_isolation" ON "Lessons"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "Exercises" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Exercises" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Exercises_tenant_isolation" ON "Exercises";

CREATE POLICY "Exercises_tenant_isolation" ON "Exercises"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "Techniques" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Techniques" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Techniques_tenant_isolation" ON "Techniques";

CREATE POLICY "Techniques_tenant_isolation" ON "Techniques"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "ReferenceMaterials" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "ReferenceMaterials" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "ReferenceMaterials_tenant_isolation" ON "ReferenceMaterials";

CREATE POLICY "ReferenceMaterials_tenant_isolation" ON "ReferenceMaterials"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260815152225_AddOrganizationId', '9.0.4');

ALTER TABLE "UserSkillProgressRecords" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserSkillProgressRecords" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserSkillProgressRecords_tenant_isolation" ON "UserSkillProgressRecords";

CREATE POLICY "UserSkillProgressRecords_tenant_isolation" ON "UserSkillProgressRecords"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "UserLessonProgressRecords" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserLessonProgressRecords" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserLessonProgressRecords_tenant_isolation" ON "UserLessonProgressRecords";

CREATE POLICY "UserLessonProgressRecords_tenant_isolation" ON "UserLessonProgressRecords"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "UserExerciseAttempts" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserExerciseAttempts" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserExerciseAttempts_tenant_isolation" ON "UserExerciseAttempts";

CREATE POLICY "UserExerciseAttempts_tenant_isolation" ON "UserExerciseAttempts"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "UserTechniqueProgress" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserTechniqueProgress" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserTechniqueProgress_tenant_isolation" ON "UserTechniqueProgress";

CREATE POLICY "UserTechniqueProgress_tenant_isolation" ON "UserTechniqueProgress"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "Skills" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Skills" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Skills_tenant_isolation" ON "Skills";

CREATE POLICY "Skills_tenant_isolation" ON "Skills"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "Topics" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Topics" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Topics_tenant_isolation" ON "Topics";

CREATE POLICY "Topics_tenant_isolation" ON "Topics"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "Lessons" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Lessons" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Lessons_tenant_isolation" ON "Lessons";

CREATE POLICY "Lessons_tenant_isolation" ON "Lessons"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "Exercises" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Exercises" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Exercises_tenant_isolation" ON "Exercises";

CREATE POLICY "Exercises_tenant_isolation" ON "Exercises"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "Techniques" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Techniques" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Techniques_tenant_isolation" ON "Techniques";

CREATE POLICY "Techniques_tenant_isolation" ON "Techniques"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "ReferenceMaterials" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "ReferenceMaterials" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "ReferenceMaterials_tenant_isolation" ON "ReferenceMaterials";

CREATE POLICY "ReferenceMaterials_tenant_isolation" ON "ReferenceMaterials"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260816113551_RefreshTenantPoliciesForPlatformStaff', '9.0.4');

ALTER TABLE "Lessons" ADD "IsArchived" boolean NOT NULL DEFAULT FALSE;

ALTER TABLE "Lessons" ADD "ParentLessonId" uuid;

ALTER TABLE "Lessons" ADD "Slug" character varying(160);

UPDATE "Lessons"
SET "Slug" = 'lesson-' || replace("Id"::text, '-', '')
WHERE "Slug" IS NULL;

ALTER TABLE "Lessons" ALTER COLUMN "Slug" SET NOT NULL;

CREATE TABLE "LessonVersions" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid,
    "LessonId" uuid NOT NULL,
    "VersionNumber" integer NOT NULL,
    "Content" jsonb NOT NULL,
    "ContentHash" character varying(64) NOT NULL,
    "Status" character varying(16) NOT NULL DEFAULT 'draft',
    "BaseVersionId" uuid,
    "IsBreaking" boolean NOT NULL,
    "CreatedBy" uuid,
    "CreatedAt" timestamp with time zone NOT NULL,
    "PublishedAt" timestamp with time zone,
    CONSTRAINT "PK_LessonVersions" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_LessonVersions_LessonVersions_BaseVersionId" FOREIGN KEY ("BaseVersionId") REFERENCES "LessonVersions" ("Id") ON DELETE SET NULL,
    CONSTRAINT "FK_LessonVersions_Lessons_LessonId" FOREIGN KEY ("LessonId") REFERENCES "Lessons" ("Id") ON DELETE CASCADE
);

CREATE UNIQUE INDEX "IX_Lessons_OrganizationId_Slug" ON "Lessons" ("OrganizationId", "Slug");

CREATE UNIQUE INDEX "IX_Lessons_Slug_Global" ON "Lessons" ("Slug") WHERE "OrganizationId" IS NULL;

CREATE INDEX "IX_Lessons_ParentLessonId" ON "Lessons" ("ParentLessonId");

CREATE INDEX "IX_LessonVersions_BaseVersionId" ON "LessonVersions" ("BaseVersionId");

CREATE UNIQUE INDEX "IX_LessonVersions_LessonId_Draft" ON "LessonVersions" ("LessonId") WHERE "Status" = 'draft';

CREATE UNIQUE INDEX "IX_LessonVersions_LessonId_VersionNumber" ON "LessonVersions" ("LessonId", "VersionNumber");

CREATE INDEX "IX_LessonVersions_OrganizationId_LessonId_VersionNumber" ON "LessonVersions" ("OrganizationId", "LessonId", "VersionNumber");

ALTER TABLE "Lessons" ADD CONSTRAINT "FK_Lessons_Lessons_ParentLessonId" FOREIGN KEY ("ParentLessonId") REFERENCES "Lessons" ("Id") ON DELETE RESTRICT;

ALTER TABLE "LessonVersions"
    ADD CONSTRAINT "CK_LessonVersions_Status"
    CHECK ("Status" IN ('draft', 'published', 'archived'));

ALTER TABLE "LessonVersions"
    ADD CONSTRAINT "CK_LessonVersions_PublishedAt"
    CHECK ("Status" <> 'published' OR "PublishedAt" IS NOT NULL);

ALTER TABLE "LessonVersions" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "LessonVersions" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "LessonVersions_tenant_isolation" ON "LessonVersions";

CREATE POLICY "LessonVersions_tenant_isolation" ON "LessonVersions"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

CREATE OR REPLACE FUNCTION "lesson_version_reject_frozen_change"()
RETURNS trigger AS $BODY$
BEGIN
    IF OLD."Status" = 'draft' THEN
        RETURN NEW;
    END IF;

    IF NEW."Content" IS DISTINCT FROM OLD."Content"
        OR NEW."ContentHash" IS DISTINCT FROM OLD."ContentHash"
        OR NEW."VersionNumber" IS DISTINCT FROM OLD."VersionNumber"
        OR NEW."LessonId" IS DISTINCT FROM OLD."LessonId"
        OR NEW."OrganizationId" IS DISTINCT FROM OLD."OrganizationId"
        OR NEW."IsBreaking" IS DISTINCT FROM OLD."IsBreaking"
        OR NEW."PublishedAt" IS DISTINCT FROM OLD."PublishedAt"
    THEN
        RAISE EXCEPTION
            'LessonVersion % is %, and a published lesson version is frozen forever. '
            'Editing it would silently re-interpret every historical attempt scored '
            'against it. Open a new draft instead.',
            OLD."Id", OLD."Status";
    END IF;

    IF OLD."Status" = 'published' AND NEW."Status" NOT IN ('published', 'archived') THEN
        RAISE EXCEPTION
            'LessonVersion % cannot go from published back to %.', OLD."Id", NEW."Status";
    END IF;

    IF OLD."Status" = 'archived' AND NEW."Status" <> 'archived' THEN
        RAISE EXCEPTION
            'LessonVersion % cannot leave archived.', OLD."Id";
    END IF;

    RETURN NEW;
END;
$BODY$ LANGUAGE plpgsql;

CREATE TRIGGER "LessonVersions_reject_frozen_change"
    BEFORE UPDATE ON "LessonVersions"
    FOR EACH ROW
    EXECUTE FUNCTION "lesson_version_reject_frozen_change"();

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260817193243_AddLessonVersioning', '9.0.4');

ALTER TABLE "UserLessonProgressRecords" ADD "LessonVersionId" uuid;

ALTER TABLE "UserExerciseAttempts" ADD "LessonVersionId" uuid;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260817195247_AddProgressLessonVersionBinding', '9.0.4');

CREATE TABLE "ProgramVersions" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "VersionNumber" integer NOT NULL,
    "Status" character varying(16) NOT NULL DEFAULT 'draft',
    "CreatedBy" uuid,
    "CreatedAt" timestamp with time zone NOT NULL,
    "PublishedAt" timestamp with time zone,
    CONSTRAINT "PK_ProgramVersions" PRIMARY KEY ("Id")
);

CREATE TABLE "ProgramEnrollments" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "ProgramVersionId" uuid NOT NULL,
    "PreviousProgramVersionId" uuid,
    "EnrolledAt" timestamp with time zone NOT NULL,
    "SwitchedAt" timestamp with time zone,
    CONSTRAINT "PK_ProgramEnrollments" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_ProgramEnrollments_ProgramVersions_ProgramVersionId" FOREIGN KEY ("ProgramVersionId") REFERENCES "ProgramVersions" ("Id") ON DELETE RESTRICT
);

CREATE TABLE "ProgramItems" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "ProgramVersionId" uuid NOT NULL,
    "SkillId" uuid NOT NULL,
    "LessonId" uuid NOT NULL,
    "LessonVersionId" uuid NOT NULL,
    "OrderIndex" integer NOT NULL,
    CONSTRAINT "PK_ProgramItems" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_ProgramItems_ProgramVersions_ProgramVersionId" FOREIGN KEY ("ProgramVersionId") REFERENCES "ProgramVersions" ("Id") ON DELETE CASCADE
);

CREATE UNIQUE INDEX "IX_ProgramEnrollments_OrganizationId_UserId" ON "ProgramEnrollments" ("OrganizationId", "UserId");

CREATE INDEX "IX_ProgramEnrollments_ProgramVersionId" ON "ProgramEnrollments" ("ProgramVersionId");

CREATE INDEX "IX_ProgramItems_LessonVersionId" ON "ProgramItems" ("LessonVersionId");

CREATE INDEX "IX_ProgramItems_OrganizationId_ProgramVersionId_OrderIndex" ON "ProgramItems" ("OrganizationId", "ProgramVersionId", "OrderIndex");

CREATE UNIQUE INDEX "IX_ProgramItems_ProgramVersionId_LessonId" ON "ProgramItems" ("ProgramVersionId", "LessonId");

CREATE UNIQUE INDEX "IX_ProgramVersions_OrganizationId_Draft" ON "ProgramVersions" ("OrganizationId") WHERE "Status" = 'draft';

CREATE UNIQUE INDEX "IX_ProgramVersions_OrganizationId_VersionNumber" ON "ProgramVersions" ("OrganizationId", "VersionNumber");

ALTER TABLE "ProgramVersions"
    ADD CONSTRAINT "CK_ProgramVersions_Status"
    CHECK ("Status" IN ('draft', 'published', 'archived'));

ALTER TABLE "ProgramVersions"
    ADD CONSTRAINT "CK_ProgramVersions_PublishedAt"
    CHECK ("Status" <> 'published' OR "PublishedAt" IS NOT NULL);

ALTER TABLE "ProgramItems"
    ADD CONSTRAINT "CK_ProgramItems_OrderIndex"
    CHECK ("OrderIndex" >= 0);

ALTER TABLE "ProgramVersions" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "ProgramVersions" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "ProgramVersions_tenant_isolation" ON "ProgramVersions";

CREATE POLICY "ProgramVersions_tenant_isolation" ON "ProgramVersions"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "ProgramItems" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "ProgramItems" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "ProgramItems_tenant_isolation" ON "ProgramItems";

CREATE POLICY "ProgramItems_tenant_isolation" ON "ProgramItems"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "ProgramEnrollments" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "ProgramEnrollments" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "ProgramEnrollments_tenant_isolation" ON "ProgramEnrollments";

CREATE POLICY "ProgramEnrollments_tenant_isolation" ON "ProgramEnrollments"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

CREATE OR REPLACE FUNCTION "program_version_reject_frozen_change"()
RETURNS trigger AS $BODY$
BEGIN
    IF OLD."Status" = 'draft' THEN
        RETURN NEW;
    END IF;

    IF NEW."VersionNumber" IS DISTINCT FROM OLD."VersionNumber"
        OR NEW."OrganizationId" IS DISTINCT FROM OLD."OrganizationId"
        OR NEW."PublishedAt" IS DISTINCT FROM OLD."PublishedAt"
    THEN
        RAISE EXCEPTION
            'ProgramVersion % is %, and a published programme version is frozen forever. '
            'Editing it would rearrange the programme of every learner pinned to it. '
            'Open a new draft instead.',
            OLD."Id", OLD."Status";
    END IF;

    IF OLD."Status" = 'published' AND NEW."Status" NOT IN ('published', 'archived') THEN
        RAISE EXCEPTION
            'ProgramVersion % cannot go from published back to %.', OLD."Id", NEW."Status";
    END IF;

    IF OLD."Status" = 'archived' AND NEW."Status" <> 'archived' THEN
        RAISE EXCEPTION
            'ProgramVersion % cannot leave archived.', OLD."Id";
    END IF;

    RETURN NEW;
END;
$BODY$ LANGUAGE plpgsql;

CREATE TRIGGER "ProgramVersions_reject_frozen_change"
    BEFORE UPDATE ON "ProgramVersions"
    FOR EACH ROW
    EXECUTE FUNCTION "program_version_reject_frozen_change"();

CREATE OR REPLACE FUNCTION "program_item_reject_frozen_change"()
RETURNS trigger AS $BODY$
DECLARE
    owning_program_version_id uuid;
    owning_status text;
BEGIN
    IF TG_OP = 'DELETE' THEN
        owning_program_version_id := OLD."ProgramVersionId";
    ELSE
        owning_program_version_id := NEW."ProgramVersionId";
    END IF;

    SELECT "Status" INTO owning_status
    FROM "ProgramVersions"
    WHERE "Id" = owning_program_version_id;

    IF NOT FOUND OR owning_status = 'draft' THEN
        IF TG_OP = 'DELETE' THEN
            RETURN OLD;
        END IF;

        RETURN NEW;
    END IF;

    RAISE EXCEPTION
        'ProgramVersion % is %, and its structure is frozen forever. Changing it would '
        'rearrange the programme of every learner pinned to it. Open a new draft instead.',
        owning_program_version_id, owning_status;
END;
$BODY$ LANGUAGE plpgsql;

CREATE TRIGGER "ProgramItems_reject_frozen_change"
    BEFORE INSERT OR UPDATE OR DELETE ON "ProgramItems"
    FOR EACH ROW
    EXECUTE FUNCTION "program_item_reject_frozen_change"();

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260817203021_AddProgramVersioning', '9.0.4');

ALTER TABLE "Techniques" ADD "BaseContentHash" character varying(64);

ALTER TABLE "Techniques" ADD "IsArchived" boolean NOT NULL DEFAULT FALSE;

ALTER TABLE "Techniques" ADD "ParentTechniqueId" uuid;

ALTER TABLE "ReferenceMaterials" ADD "BaseContentHash" character varying(64);

ALTER TABLE "ReferenceMaterials" ADD "IsArchived" boolean NOT NULL DEFAULT FALSE;

ALTER TABLE "ReferenceMaterials" ADD "ParentMaterialId" uuid;

CREATE INDEX "IX_Techniques_ParentTechniqueId" ON "Techniques" ("ParentTechniqueId");

CREATE INDEX "IX_ReferenceMaterials_ParentMaterialId" ON "ReferenceMaterials" ("ParentMaterialId");

ALTER TABLE "ReferenceMaterials" ADD CONSTRAINT "FK_ReferenceMaterials_ReferenceMaterials_ParentMaterialId" FOREIGN KEY ("ParentMaterialId") REFERENCES "ReferenceMaterials" ("Id") ON DELETE RESTRICT;

ALTER TABLE "Techniques" ADD CONSTRAINT "FK_Techniques_Techniques_ParentTechniqueId" FOREIGN KEY ("ParentTechniqueId") REFERENCES "Techniques" ("Id") ON DELETE RESTRICT;

ALTER TABLE "Techniques"
    ADD CONSTRAINT "CK_Techniques_OverrideHasOwner"
    CHECK ("ParentTechniqueId" IS NULL OR "OrganizationId" IS NOT NULL);

ALTER TABLE "ReferenceMaterials"
    ADD CONSTRAINT "CK_ReferenceMaterials_OverrideHasOwner"
    CHECK ("ParentMaterialId" IS NULL OR "OrganizationId" IS NOT NULL);

ALTER TABLE "Lessons"
    ADD CONSTRAINT "CK_Lessons_OverrideHasOwner"
    CHECK ("ParentLessonId" IS NULL OR "OrganizationId" IS NOT NULL);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260817211121_AddContentOverrides', '9.0.4');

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
VALUES ('20260817215519_AddOrganizationProfileReplica', '9.0.4');

CREATE TABLE "Assignments" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "CreatedBy" uuid,
    "Title" character varying(200) NOT NULL,
    "Goal" character varying(2000),
    "SourceType" character varying(16) NOT NULL,
    "SourceRef" character varying(200),
    "Content" jsonb NOT NULL,
    "Audience" jsonb NOT NULL,
    "OpensAt" timestamp with time zone,
    "Deadline" timestamp with time zone,
    "CompletionRule" jsonb NOT NULL,
    "RepeatSchedule" jsonb,
    "Status" character varying(16) NOT NULL DEFAULT 'draft',
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    "ActivatedAt" timestamp with time zone,
    "ClosedAt" timestamp with time zone,
    CONSTRAINT "PK_Assignments" PRIMARY KEY ("Id")
);

CREATE TABLE "AssignmentProgressRecords" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "AssignmentId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "Status" character varying(20) NOT NULL DEFAULT 'not_started',
    "BestScore" integer,
    "AttemptCount" integer NOT NULL,
    "FirstOpenedAt" timestamp with time zone,
    "CompletedAt" timestamp with time zone,
    CONSTRAINT "PK_AssignmentProgressRecords" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_AssignmentProgressRecords_Assignments_AssignmentId" FOREIGN KEY ("AssignmentId") REFERENCES "Assignments" ("Id") ON DELETE RESTRICT
);

CREATE INDEX "IX_AssignmentProgressRecords_AssignmentId_Status" ON "AssignmentProgressRecords" ("AssignmentId", "Status");

CREATE UNIQUE INDEX "IX_AssignmentProgressRecords_OrganizationId_AssignmentId_UserId" ON "AssignmentProgressRecords" ("OrganizationId", "AssignmentId", "UserId");

CREATE INDEX "IX_AssignmentProgressRecords_OrganizationId_UserId_Status" ON "AssignmentProgressRecords" ("OrganizationId", "UserId", "Status");

CREATE INDEX "IX_Assignments_OrganizationId_CreatedAt" ON "Assignments" ("OrganizationId", "CreatedAt");

CREATE INDEX "IX_Assignments_OrganizationId_Status_Deadline" ON "Assignments" ("OrganizationId", "Status", "Deadline");

ALTER TABLE "Assignments"
    ADD CONSTRAINT "CK_Assignments_Status"
    CHECK ("Status" IN ('draft', 'active', 'closed'));

ALTER TABLE "Assignments"
    ADD CONSTRAINT "CK_Assignments_SourceType"
    CHECK ("SourceType" IN ('training', 'manual', 'gap_detected'));

ALTER TABLE "Assignments"
    ADD CONSTRAINT "CK_Assignments_ManualHasNoSourceRef"
    CHECK ("SourceType" <> 'manual' OR "SourceRef" IS NULL);

ALTER TABLE "Assignments"
    ADD CONSTRAINT "CK_Assignments_Schedule"
    CHECK ("Deadline" IS NULL OR "OpensAt" IS NULL OR "Deadline" > "OpensAt");

ALTER TABLE "Assignments"
    ADD CONSTRAINT "CK_Assignments_ActivatedAt"
    CHECK ("Status" = 'draft' OR "ActivatedAt" IS NOT NULL);

ALTER TABLE "Assignments"
    ADD CONSTRAINT "CK_Assignments_ClosedAt"
    CHECK ("Status" <> 'closed' OR "ClosedAt" IS NOT NULL);

ALTER TABLE "Assignments"
    ADD CONSTRAINT "CK_Assignments_Content"
    CHECK (jsonb_typeof("Content") = 'object');

ALTER TABLE "Assignments"
    ADD CONSTRAINT "CK_Assignments_Audience"
    CHECK (jsonb_typeof("Audience") = 'object' AND jsonb_exists("Audience", 'kind'));

ALTER TABLE "Assignments"
    ADD CONSTRAINT "CK_Assignments_CompletionRule"
    CHECK (jsonb_typeof("CompletionRule") = 'object' AND jsonb_exists("CompletionRule", 'kind'));

ALTER TABLE "Assignments"
    ADD CONSTRAINT "CK_Assignments_RepeatSchedule"
    CHECK ("RepeatSchedule" IS NULL
           OR (jsonb_typeof("RepeatSchedule") = 'object' AND jsonb_exists("RepeatSchedule", 'kind')));

ALTER TABLE "AssignmentProgressRecords"
    ADD CONSTRAINT "CK_AssignmentProgressRecords_Status"
    CHECK ("Status" IN ('not_started', 'in_progress', 'completed', 'failed_threshold'));

ALTER TABLE "AssignmentProgressRecords"
    ADD CONSTRAINT "CK_AssignmentProgressRecords_BestScore"
    CHECK ("BestScore" IS NULL OR ("BestScore" >= 0 AND "BestScore" <= 100));

ALTER TABLE "AssignmentProgressRecords"
    ADD CONSTRAINT "CK_AssignmentProgressRecords_AttemptCount"
    CHECK ("AttemptCount" >= 0);

ALTER TABLE "AssignmentProgressRecords"
    ADD CONSTRAINT "CK_AssignmentProgressRecords_CompletedAt"
    CHECK ("Status" <> 'completed' OR "CompletedAt" IS NOT NULL);

ALTER TABLE "AssignmentProgressRecords"
    ADD CONSTRAINT "CK_AssignmentProgressRecords_FirstOpenedAt"
    CHECK ("Status" = 'not_started' OR "FirstOpenedAt" IS NOT NULL);

ALTER TABLE "Assignments" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Assignments" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Assignments_tenant_isolation" ON "Assignments";

CREATE POLICY "Assignments_tenant_isolation" ON "Assignments"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "AssignmentProgressRecords" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "AssignmentProgressRecords" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "AssignmentProgressRecords_tenant_isolation" ON "AssignmentProgressRecords";

CREATE POLICY "AssignmentProgressRecords_tenant_isolation" ON "AssignmentProgressRecords"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

CREATE OR REPLACE FUNCTION "assignment_reject_frozen_change"()
RETURNS trigger AS $BODY$
BEGIN
    IF OLD."Status" = 'closed' THEN
        IF NEW IS DISTINCT FROM OLD THEN
            RAISE EXCEPTION
                'Assignment % is closed, and a closed assignment is a record of what was '
                'asked and what happened. Create a new assignment instead.',
                OLD."Id";
        END IF;

        RETURN NEW;
    END IF;

    IF OLD."Status" = 'draft' THEN
        IF NEW."Status" NOT IN ('draft', 'active') THEN
            RAISE EXCEPTION
                'Assignment % is a draft and can only be issued, not moved to %.',
                OLD."Id", NEW."Status";
        END IF;

        RETURN NEW;
    END IF;

    IF NEW."OrganizationId" IS DISTINCT FROM OLD."OrganizationId"
        OR NEW."SourceType" IS DISTINCT FROM OLD."SourceType"
        OR NEW."SourceRef" IS DISTINCT FROM OLD."SourceRef"
        OR NEW."Content" IS DISTINCT FROM OLD."Content"
        OR NEW."CompletionRule" IS DISTINCT FROM OLD."CompletionRule"
        OR NEW."ActivatedAt" IS DISTINCT FROM OLD."ActivatedAt"
    THEN
        RAISE EXCEPTION
            'Assignment % has been issued, so what it asks for and what counts as done are '
            'frozen. Every score already recorded was measured against them. Close it and '
            'create a new assignment instead.',
            OLD."Id";
    END IF;

    IF NEW."Status" NOT IN ('active', 'closed') THEN
        RAISE EXCEPTION
            'Assignment % cannot go from active back to %.', OLD."Id", NEW."Status";
    END IF;

    RETURN NEW;
END;
$BODY$ LANGUAGE plpgsql;

CREATE TRIGGER "Assignments_reject_frozen_change"
    BEFORE UPDATE ON "Assignments"
    FOR EACH ROW
    EXECUTE FUNCTION "assignment_reject_frozen_change"();

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260817223606_AddAssignments', '9.0.4');

CREATE TABLE "UserDialogScores" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "SessionId" character varying(64) NOT NULL,
    "DialogModeKey" character varying(100) NOT NULL,
    "DialogModeId" uuid NOT NULL,
    "Score" integer NOT NULL,
    "EvaluatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_UserDialogScores" PRIMARY KEY ("Id")
);

CREATE INDEX "IX_UserDialogScores_OrganizationId_UserId_DialogModeKey_Evalua~" ON "UserDialogScores" ("OrganizationId", "UserId", "DialogModeKey", "EvaluatedAt");

CREATE UNIQUE INDEX "IX_UserDialogScores_OrganizationId_UserId_SessionId" ON "UserDialogScores" ("OrganizationId", "UserId", "SessionId");

ALTER TABLE "UserDialogScores"
    ADD CONSTRAINT "CK_UserDialogScores_Score"
    CHECK ("Score" >= 0 AND "Score" <= 100);

ALTER TABLE "UserDialogScores"
    ADD CONSTRAINT "CK_UserDialogScores_SessionId"
    CHECK (length(btrim("SessionId")) > 0);

ALTER TABLE "UserDialogScores"
    ADD CONSTRAINT "CK_UserDialogScores_DialogModeKey"
    CHECK (length(btrim("DialogModeKey")) > 0);

ALTER TABLE "UserDialogScores" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserDialogScores" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserDialogScores_tenant_isolation" ON "UserDialogScores";

CREATE POLICY "UserDialogScores_tenant_isolation" ON "UserDialogScores"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260817225702_AddAssignmentThresholdEvaluation', '9.0.4');

ALTER TABLE "Assignments" ADD "DeadlineNoticeSentAt" timestamp with time zone;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260817234012_AddAssignmentDeadlineNotice', '9.0.4');

ALTER TABLE "Assignments" ADD "RepeatOfAssignmentId" uuid;

ALTER TABLE "Assignments" ADD "RepeatWaveIndex" integer;

CREATE UNIQUE INDEX "IX_Assignments_RepeatOfAssignmentId_RepeatWaveIndex" ON "Assignments" ("RepeatOfAssignmentId", "RepeatWaveIndex") WHERE "RepeatOfAssignmentId" IS NOT NULL;

ALTER TABLE "Assignments" ADD CONSTRAINT "FK_Assignments_Assignments_RepeatOfAssignmentId" FOREIGN KEY ("RepeatOfAssignmentId") REFERENCES "Assignments" ("Id") ON DELETE RESTRICT;

ALTER TABLE "Assignments"
    ADD CONSTRAINT "CK_Assignments_RepeatWave"
    CHECK (("RepeatOfAssignmentId" IS NULL) = ("RepeatWaveIndex" IS NULL)
           AND ("RepeatWaveIndex" IS NULL OR "RepeatWaveIndex" >= 1));

ALTER TABLE "Assignments"
    ADD CONSTRAINT "CK_Assignments_RepeatNoCascade"
    CHECK ("RepeatOfAssignmentId" IS NULL OR "RepeatSchedule" IS NULL);

ALTER TABLE "Assignments"
    ADD CONSTRAINT "CK_Assignments_RepeatNotSelf"
    CHECK ("RepeatOfAssignmentId" IS DISTINCT FROM "Id");

CREATE OR REPLACE FUNCTION "assignment_reject_frozen_change"()
RETURNS trigger AS $BODY$
BEGIN
    IF OLD."Status" = 'closed' THEN
        IF NEW IS DISTINCT FROM OLD THEN
            RAISE EXCEPTION
                'Assignment % is closed, and a closed assignment is a record of what was '
                'asked and what happened. Create a new assignment instead.',
                OLD."Id";
        END IF;

        RETURN NEW;
    END IF;

    IF OLD."Status" = 'draft' THEN
        IF NEW."Status" NOT IN ('draft', 'active') THEN
            RAISE EXCEPTION
                'Assignment % is a draft and can only be issued, not moved to %.',
                OLD."Id", NEW."Status";
        END IF;

        RETURN NEW;
    END IF;

    IF NEW."OrganizationId" IS DISTINCT FROM OLD."OrganizationId"
        OR NEW."SourceType" IS DISTINCT FROM OLD."SourceType"
        OR NEW."SourceRef" IS DISTINCT FROM OLD."SourceRef"
        OR NEW."Content" IS DISTINCT FROM OLD."Content"
        OR NEW."CompletionRule" IS DISTINCT FROM OLD."CompletionRule"
        OR NEW."ActivatedAt" IS DISTINCT FROM OLD."ActivatedAt"
        OR NEW."RepeatOfAssignmentId" IS DISTINCT FROM OLD."RepeatOfAssignmentId"
        OR NEW."RepeatWaveIndex" IS DISTINCT FROM OLD."RepeatWaveIndex"
    THEN
        RAISE EXCEPTION
            'Assignment % has been issued, so what it asks for and what counts as done are '
            'frozen. Every score already recorded was measured against them. Close it and '
            'create a new assignment instead.',
            OLD."Id";
    END IF;

    IF NEW."Status" NOT IN ('active', 'closed') THEN
        RAISE EXCEPTION
            'Assignment % cannot go from active back to %.', OLD."Id", NEW."Status";
    END IF;

    RETURN NEW;
END;
$BODY$ LANGUAGE plpgsql;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260818001925_AddAssignmentRepeats', '9.0.4');

CREATE TABLE "DialogReviewNotes" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "Kind" character varying(20) NOT NULL DEFAULT 'coaching_note',
    "SessionId" character varying(64) NOT NULL,
    "DialogModeKey" character varying(100) NOT NULL,
    "SubjectUserId" uuid NOT NULL,
    "AuthorUserId" uuid NOT NULL,
    "QuotedFromMessageIndex" integer,
    "QuotedToMessageIndex" integer,
    "QuotedText" character varying(8000),
    "Comment" character varying(4000) NOT NULL,
    "DisputedScore" integer,
    "Status" character varying(20) NOT NULL DEFAULT 'open',
    "Resolution" character varying(4000),
    "AdjustedScore" integer,
    "ResolvedBy" uuid,
    "ResolvedAt" timestamp with time zone,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_DialogReviewNotes" PRIMARY KEY ("Id")
);

CREATE INDEX "IX_DialogReviewNotes_OrganizationId_Kind_Status_CreatedAt" ON "DialogReviewNotes" ("OrganizationId", "Kind", "Status", "CreatedAt");

CREATE INDEX "IX_DialogReviewNotes_OrganizationId_SessionId" ON "DialogReviewNotes" ("OrganizationId", "SessionId");

CREATE INDEX "IX_DialogReviewNotes_OrganizationId_SubjectUserId_Status" ON "DialogReviewNotes" ("OrganizationId", "SubjectUserId", "Status");

CREATE UNIQUE INDEX "UX_DialogReviewNotes_OpenDisputePerSession"
    ON "DialogReviewNotes" ("OrganizationId", "SessionId")
    WHERE "Kind" = 'score_dispute' AND "Status" = 'open';

ALTER TABLE "DialogReviewNotes"
    ADD CONSTRAINT "CK_DialogReviewNotes_Kind"
    CHECK ("Kind" IN ('coaching_note', 'score_dispute'));

ALTER TABLE "DialogReviewNotes"
    ADD CONSTRAINT "CK_DialogReviewNotes_Status"
    CHECK (
        ("Kind" = 'coaching_note' AND "Status" IN ('open', 'acknowledged'))
        OR ("Kind" = 'score_dispute' AND "Status" IN ('open', 'upheld', 'rejected'))
    );

ALTER TABLE "DialogReviewNotes"
    ADD CONSTRAINT "CK_DialogReviewNotes_Author"
    CHECK ("Kind" <> 'score_dispute' OR "AuthorUserId" = "SubjectUserId");

ALTER TABLE "DialogReviewNotes"
    ADD CONSTRAINT "CK_DialogReviewNotes_Comment"
    CHECK (length(btrim("Comment")) > 0);

ALTER TABLE "DialogReviewNotes"
    ADD CONSTRAINT "CK_DialogReviewNotes_SessionId"
    CHECK (length(btrim("SessionId")) > 0);

ALTER TABLE "DialogReviewNotes"
    ADD CONSTRAINT "CK_DialogReviewNotes_Quote"
    CHECK (
        ("QuotedFromMessageIndex" IS NULL OR "QuotedFromMessageIndex" >= 0)
        AND ("QuotedToMessageIndex" IS NULL OR "QuotedToMessageIndex" >= 0)
        AND (
            "QuotedFromMessageIndex" IS NULL
            OR "QuotedToMessageIndex" IS NULL
            OR "QuotedToMessageIndex" >= "QuotedFromMessageIndex"
        )
    );

ALTER TABLE "DialogReviewNotes"
    ADD CONSTRAINT "CK_DialogReviewNotes_Scores"
    CHECK (
        ("DisputedScore" IS NULL OR ("DisputedScore" >= 0 AND "DisputedScore" <= 100))
        AND ("AdjustedScore" IS NULL OR ("AdjustedScore" >= 0 AND "AdjustedScore" <= 100))
        AND ("AdjustedScore" IS NULL OR "Status" = 'upheld')
    );

ALTER TABLE "DialogReviewNotes"
    ADD CONSTRAINT "CK_DialogReviewNotes_CoachingNoteQuote"
    CHECK (
        "Kind" <> 'coaching_note'
        OR ("QuotedText" IS NOT NULL AND length(btrim("QuotedText")) > 0)
    );

ALTER TABLE "DialogReviewNotes" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "DialogReviewNotes" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "DialogReviewNotes_tenant_isolation" ON "DialogReviewNotes";

CREATE POLICY "DialogReviewNotes_tenant_isolation" ON "DialogReviewNotes"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260818005249_AddDialogReviewNotes', '9.0.4');

CREATE TABLE "ContentGenerationJobs" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "CreatedBy" uuid,
    "Title" character varying(200) NOT NULL,
    "SourceMaterial" text NOT NULL,
    "Status" character varying(20) NOT NULL DEFAULT 'structuring',
    "Structure" jsonb,
    "StructuredAt" timestamp with time zone,
    "ApprovedAt" timestamp with time zone,
    "ApprovedBy" uuid,
    "ProducedLessonId" uuid,
    "ProducedLessonVersionId" uuid,
    "ProducedExerciseCount" integer NOT NULL,
    "GeneratedAt" timestamp with time zone,
    "FailureReason" character varying(1000),
    "Attempts" integer NOT NULL,
    "ClaimedAt" timestamp with time zone,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_ContentGenerationJobs" PRIMARY KEY ("Id")
);

CREATE INDEX "IX_ContentGenerationJobs_OrganizationId_CreatedAt" ON "ContentGenerationJobs" ("OrganizationId", "CreatedAt");

CREATE INDEX "IX_ContentGenerationJobs_OrganizationId_ProducedLessonId" ON "ContentGenerationJobs" ("OrganizationId", "ProducedLessonId");

CREATE INDEX "IX_ContentGenerationJobs_OrganizationId_Status_CreatedAt" ON "ContentGenerationJobs" ("OrganizationId", "Status", "CreatedAt");

ALTER TABLE "ContentGenerationJobs"
    ADD CONSTRAINT "CK_ContentGenerationJobs_Status"
    CHECK ("Status" IN ('structuring', 'awaiting_review', 'generating', 'completed', 'failed'));

ALTER TABLE "ContentGenerationJobs"
    ADD CONSTRAINT "CK_ContentGenerationJobs_Checkpoint"
    CHECK (
        "Status" <> 'generating'
        OR ("Structure" IS NOT NULL AND "ApprovedAt" IS NOT NULL)
    );

ALTER TABLE "ContentGenerationJobs"
    ADD CONSTRAINT "CK_ContentGenerationJobs_Structure"
    CHECK (
        ("Status" <> 'awaiting_review' OR "Structure" IS NOT NULL)
        AND ("ApprovedAt" IS NULL OR "Structure" IS NOT NULL)
    );

ALTER TABLE "ContentGenerationJobs"
    ADD CONSTRAINT "CK_ContentGenerationJobs_Produced"
    CHECK (
        "ProducedLessonId" IS NULL
        OR ("Status" = 'completed' AND "ApprovedAt" IS NOT NULL AND "GeneratedAt" IS NOT NULL)
    );

ALTER TABLE "ContentGenerationJobs"
    ADD CONSTRAINT "CK_ContentGenerationJobs_Counters"
    CHECK ("Attempts" >= 0 AND "ProducedExerciseCount" >= 0);

ALTER TABLE "ContentGenerationJobs"
    ADD CONSTRAINT "CK_ContentGenerationJobs_Input"
    CHECK (length(btrim("Title")) > 0 AND length(btrim("SourceMaterial")) > 0);

ALTER TABLE "ContentGenerationJobs" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "ContentGenerationJobs" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "ContentGenerationJobs_tenant_isolation" ON "ContentGenerationJobs";

CREATE POLICY "ContentGenerationJobs_tenant_isolation" ON "ContentGenerationJobs"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260818020720_AddContentGenerationJobs', '9.0.4');

ALTER TABLE "ContentGenerationJobs" ADD "Insufficiency" jsonb;

ALTER TABLE "ContentGenerationJobs" ADD "StructuredMaterialLength" integer NOT NULL DEFAULT 0;

ALTER TABLE "ContentGenerationJobs"
    DROP CONSTRAINT "CK_ContentGenerationJobs_Status";

ALTER TABLE "ContentGenerationJobs"
    ADD CONSTRAINT "CK_ContentGenerationJobs_Status"
    CHECK ("Status" IN (
        'structuring', 'awaiting_review', 'generating', 'completed', 'failed', 'insufficient'
    ));

ALTER TABLE "ContentGenerationJobs"
    ADD CONSTRAINT "CK_ContentGenerationJobs_Insufficiency"
    CHECK (
        ("Status" = 'insufficient') = ("Insufficiency" IS NOT NULL)
    );

ALTER TABLE "ContentGenerationJobs"
    DROP CONSTRAINT "CK_ContentGenerationJobs_Counters";

ALTER TABLE "ContentGenerationJobs"
    ADD CONSTRAINT "CK_ContentGenerationJobs_Counters"
    CHECK (
        "Attempts" >= 0
        AND "ProducedExerciseCount" >= 0
        AND "StructuredMaterialLength" >= 0
        AND "StructuredMaterialLength" <= length("SourceMaterial")
    );

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260818023317_AddContentGenerationSufficiency', '9.0.4');

ALTER TABLE "ContentGenerationJobs" ADD "GapSourceRef" character varying(200);

CREATE TABLE "TeamSkillGapDismissals" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "StageKey" character varying(64) NOT NULL,
    "DismissedBy" uuid,
    "DismissedAt" timestamp with time zone NOT NULL,
    "ExpiresAt" timestamp with time zone NOT NULL,
    "AccuracyPercentAtDismissal" integer NOT NULL,
    "AttemptCountAtDismissal" integer NOT NULL,
    "Note" character varying(500),
    CONSTRAINT "PK_TeamSkillGapDismissals" PRIMARY KEY ("Id")
);

CREATE INDEX "IX_ContentGenerationJobs_OrganizationId_GapSourceRef" ON "ContentGenerationJobs" ("OrganizationId", "GapSourceRef") WHERE "GapSourceRef" IS NOT NULL;

CREATE UNIQUE INDEX "IX_TeamSkillGapDismissals_OrganizationId_StageKey" ON "TeamSkillGapDismissals" ("OrganizationId", "StageKey");

ALTER TABLE "ContentGenerationJobs"
    ADD CONSTRAINT "CK_ContentGenerationJobs_GapSourceRef"
    CHECK ("GapSourceRef" IS NULL OR "GapSourceRef" LIKE 'skill-gap:%@%');

ALTER TABLE "TeamSkillGapDismissals"
    ADD CONSTRAINT "CK_TeamSkillGapDismissals_Window"
    CHECK ("ExpiresAt" > "DismissedAt");

ALTER TABLE "TeamSkillGapDismissals"
    ADD CONSTRAINT "CK_TeamSkillGapDismissals_Measurement"
    CHECK (
        "AccuracyPercentAtDismissal" BETWEEN 0 AND 100
        AND "AttemptCountAtDismissal" >= 0
    );

ALTER TABLE "TeamSkillGapDismissals"
    ADD CONSTRAINT "CK_TeamSkillGapDismissals_StageKey"
    CHECK (
        length(btrim("StageKey")) > 0
        AND "StageKey" NOT LIKE '%:%'
        AND "StageKey" NOT LIKE '%@%'
    );

ALTER TABLE "TeamSkillGapDismissals" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "TeamSkillGapDismissals" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "TeamSkillGapDismissals_tenant_isolation" ON "TeamSkillGapDismissals";

CREATE POLICY "TeamSkillGapDismissals_tenant_isolation" ON "TeamSkillGapDismissals"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260818032546_AddTeamSkillGaps', '9.0.4');

CREATE TABLE "ContentAdaptationJobs" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "CreatedBy" uuid,
    "Mode" character varying(32) NOT NULL DEFAULT 'tone_rewrite',
    "StageKey" character varying(64) NOT NULL,
    "Status" character varying(20) NOT NULL DEFAULT 'preparing',
    "ItemCount" integer NOT NULL,
    "ClaimedAt" timestamp with time zone,
    "FailureReason" character varying(1000),
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    "CompletedAt" timestamp with time zone,
    CONSTRAINT "PK_ContentAdaptationJobs" PRIMARY KEY ("Id")
);

CREATE TABLE "ContentAdaptationItems" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "JobId" uuid NOT NULL,
    "ExerciseId" uuid NOT NULL,
    "LessonId" uuid NOT NULL,
    "LessonTitle" character varying(300) NOT NULL,
    "ExerciseType" character varying(50) NOT NULL,
    "OrderInLesson" integer NOT NULL,
    "BaseContentHash" character varying(64) NOT NULL,
    "Status" character varying(20) NOT NULL DEFAULT 'pending',
    "ProposedContent" jsonb,
    "ChangeSummary" character varying(500),
    "ChangedFieldCount" integer NOT NULL,
    "Findings" jsonb,
    "AppliedExerciseId" uuid,
    "AppliedAt" timestamp with time zone,
    "ResolvedBy" uuid,
    "ResolvedAt" timestamp with time zone,
    "Attempts" integer NOT NULL,
    "FailureReason" character varying(1000),
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_ContentAdaptationItems" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_ContentAdaptationItems_ContentAdaptationJobs_JobId" FOREIGN KEY ("JobId") REFERENCES "ContentAdaptationJobs" ("Id") ON DELETE CASCADE
);

CREATE INDEX "IX_ContentAdaptationItems_JobId" ON "ContentAdaptationItems" ("JobId");

CREATE INDEX "IX_ContentAdaptationItems_OrganizationId_ExerciseId_Status" ON "ContentAdaptationItems" ("OrganizationId", "ExerciseId", "Status");

CREATE INDEX "IX_ContentAdaptationItems_OrganizationId_JobId_LessonId_OrderI~" ON "ContentAdaptationItems" ("OrganizationId", "JobId", "LessonId", "OrderInLesson");

CREATE INDEX "IX_ContentAdaptationItems_OrganizationId_JobId_Status" ON "ContentAdaptationItems" ("OrganizationId", "JobId", "Status");

CREATE INDEX "IX_ContentAdaptationJobs_OrganizationId_CreatedAt" ON "ContentAdaptationJobs" ("OrganizationId", "CreatedAt");

CREATE INDEX "IX_ContentAdaptationJobs_OrganizationId_Status_CreatedAt" ON "ContentAdaptationJobs" ("OrganizationId", "Status", "CreatedAt");

CREATE UNIQUE INDEX "UX_ContentAdaptationJobs_Live" ON "ContentAdaptationJobs" ("OrganizationId", "Mode", "StageKey") WHERE "Status" IN ('preparing', 'awaiting_review');

ALTER TABLE "ContentAdaptationJobs"
    ADD CONSTRAINT "CK_ContentAdaptationJobs_Mode"
    CHECK ("Mode" IN ('tone_rewrite', 'quality_review'));

ALTER TABLE "ContentAdaptationJobs"
    ADD CONSTRAINT "CK_ContentAdaptationJobs_Status"
    CHECK ("Status" IN ('preparing', 'awaiting_review', 'completed', 'failed'));

ALTER TABLE "ContentAdaptationJobs"
    ADD CONSTRAINT "CK_ContentAdaptationJobs_StageKey"
    CHECK (length(btrim("StageKey")) > 0);

ALTER TABLE "ContentAdaptationJobs"
    ADD CONSTRAINT "CK_ContentAdaptationJobs_ItemCount"
    CHECK ("ItemCount" >= 0);

ALTER TABLE "ContentAdaptationJobs"
    ADD CONSTRAINT "CK_ContentAdaptationJobs_Completed"
    CHECK (("Status" IN ('completed', 'failed')) = ("CompletedAt" IS NOT NULL));

ALTER TABLE "ContentAdaptationItems"
    ADD CONSTRAINT "CK_ContentAdaptationItems_Status"
    CHECK ("Status" IN ('pending', 'proposed', 'unchanged', 'accepted', 'rejected', 'failed'));

ALTER TABLE "ContentAdaptationItems"
    ADD CONSTRAINT "CK_ContentAdaptationItems_Counters"
    CHECK ("Attempts" >= 0 AND "ChangedFieldCount" >= 0 AND length("BaseContentHash") = 64);

ALTER TABLE "ContentAdaptationItems"
    ADD CONSTRAINT "CK_ContentAdaptationItems_Proposal"
    CHECK (
        ("Status" <> 'accepted' OR (
            "ProposedContent" IS NOT NULL
            AND "AppliedAt" IS NOT NULL
            AND "AppliedExerciseId" IS NOT NULL))
        AND ("AppliedAt" IS NULL OR "Status" = 'accepted')
        AND ("Status" <> 'proposed' OR "ProposedContent" IS NOT NULL OR "Findings" IS NOT NULL)
    );

ALTER TABLE "ContentAdaptationItems"
    ADD CONSTRAINT "CK_ContentAdaptationItems_Resolution"
    CHECK (("Status" IN ('accepted', 'rejected')) = ("ResolvedAt" IS NOT NULL));

ALTER TABLE "ContentAdaptationJobs"
    ADD CONSTRAINT "UQ_ContentAdaptationJobs_Id_OrganizationId"
    UNIQUE ("Id", "OrganizationId");

ALTER TABLE "ContentAdaptationItems"
    ADD CONSTRAINT "FK_ContentAdaptationItems_Job_Organization"
    FOREIGN KEY ("JobId", "OrganizationId")
    REFERENCES "ContentAdaptationJobs" ("Id", "OrganizationId")
    ON DELETE CASCADE;

ALTER TABLE "ContentAdaptationJobs" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "ContentAdaptationJobs" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "ContentAdaptationJobs_tenant_isolation" ON "ContentAdaptationJobs";

CREATE POLICY "ContentAdaptationJobs_tenant_isolation" ON "ContentAdaptationJobs"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "ContentAdaptationItems" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "ContentAdaptationItems" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "ContentAdaptationItems_tenant_isolation" ON "ContentAdaptationItems";

CREATE POLICY "ContentAdaptationItems_tenant_isolation" ON "ContentAdaptationItems"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260818040212_AddContentAdaptationBatches', '9.0.4');

INSERT INTO "Techniques" (
    "Id", "Slug", "Name", "Summary", "Body", "CaseJson", "Tags",
    "PrimarySkillId", "Difficulty", "SortOrder", "CreatedAt", "UpdatedAt")
SELECT md5('phone-course/' || (article->>'slug'))::uuid, article->>'slug', article->>'name', article->>'summary',
       array_to_string(ARRAY(SELECT jsonb_array_elements_text(article->'paragraphs')), E'\n\n')
       || E'\n\n### Проверь себя\n\n' || (article->>'practice')
       || E'\n\n' || CASE WHEN source."Id" IS NULL THEN 'Урок «' || (article->>'lesson') || '»'
               ELSE '[Урок «' || (article->>'lesson') || '»](/session/' || source."Id" || ')' END,
       jsonb_build_object('title', article->>'exampleTitle',
           'body', array_to_string(ARRAY(SELECT jsonb_array_elements_text(article->'exampleParagraphs')), E'\n\n')),
       ARRAY(SELECT jsonb_array_elements_text(article->'tags')),
       skill."Id", (article->>'difficulty')::integer, ordinality, now(), now()
FROM jsonb_array_elements($articles$[
  {
    "slug": "phone-benefit",
    "name": "Выгода словами клиента",
    "summary": "Привяжи свойство продукта к задаче, которую покупатель сам назвал. Тогда ему будет понятно, зачем эта возможность нужна именно в его ситуации.",
    "lesson": "Когда преимущество становится выгодой",
    "paragraphs": [
      "На звонке легко сказать «Вам так будет удобнее». Чтобы объяснить, в чём удобство, нужно знать две вещи — что ты предлагаешь и чего хочет покупатель.",
      "Характеристика — что входит в предложение? Это факт о товаре или услуге. Например, запись каждого занятия появляется в личном кабинете в тот же вечер.",
      "Преимущество — что благодаря этому можно сделать? Пропущенный урок можно посмотреть позже. Тот, кто был на занятии, может переслушать трудное место.",
      "Выгода — чем это поможет именно этому человеку? Выгода связана с целью, которую покупатель назвал или подтвердил. «Хочу найти ошибку в своём расчёте», — говорит ученик. Ему запись поможет остановиться на нужном шаге и сверить цифры с разбором преподавателя."
    ],
    "practice": "Попробуй закончить фразу «Вам это пригодится, когда…» словами покупателя. Если конец фразы пришлось придумать, спроси, для какой задачи он выбирает продукт.",
    "exampleTitle": "Одна фраза в двух звонках",
    "exampleParagraphs": [
      "«Пропущенный урок можно посмотреть вечером», — говорит продавец в обоих звонках.",
      "Первый покупатель. «А у вас остаются записи занятий?»",
      "Может, он ходит на все занятия и хочет переслушивать объяснения. Слова про пропущенный урок пока описывают преимущество. Уточнить его задачу поможет вопрос «Что вы хотели бы потом посмотреть в записи?»",
      "Второй покупатель. «В четверг я на смене. Как мне наверстать тему до субботней практики?»",
      "Слова «до субботней практики» подсказывают, почему важен срок. Запись появится ещё в четверг, и ученик сможет разобрать тему к субботе. Здесь та же фраза продавца объясняет выгоду."
    ],
    "tags": [
      "Разговор по телефону",
      "выгода"
    ],
    "difficulty": 1
  },
  {
    "slug": "phone-last-example",
    "name": "Вопрос о последнем случае",
    "summary": "Когда клиент говорит «у нас это вечно», попроси рассказать, что произошло в последний раз. Один эпизод подскажет, какой вопрос задать дальше.",
    "lesson": "Что было в последний раз?",
    "paragraphs": [
      "«Мы часто переносим записи». Уже хочется предложить напоминания. А если записи двигает сам мастер, потому что задерживается на выезде? Одно слово «часто» пока ничего об этом не говорит.",
      "Общее впечатление. Человек описывает, как ему запомнилась ситуация. Пока ты знаешь только то, что клиент замечает частые переносы. Причину и частоту ещё предстоит выяснить.",
      "Конкретный случай. Попроси вспомнить один перенос. Кто о нём сообщил? Что пришлось сделать потом? Выбери один вопрос и дай человеку рассказать.",
      "Граница вывода. Из рассказа можно понять, что произошло в тот раз. Чтобы узнать, как часто это повторяется, отдельно спроси про понятный период, например про прошлый месяц."
    ],
    "practice": "Верни собеседнику один факт из рассказа и оставь паузу. «Вы начали править файл из письма. Как обнаружили, что появился новый?» Такой вопрос помогает восстановить ход событий.",
    "exampleTitle": "Как один вопрос меняет ответ",
    "exampleParagraphs": [
      "Клиент. «У нас с согласованием макетов вечно какая-то путаница».",
      "«Помогли бы уведомления о новых версиях?» Клиент вполне может ответить «может быть». Ты услышишь его мнение о своей идее. Пока всё ещё непонятно, где возникла путаница.",
      "На вопрос «А как вы согласовывали последний макет?» клиент отвечает: «В четверг я открыл вложение из старого письма. Внёс правки и только потом увидел, что дизайнер уже прислал другой файл».",
      "Клиент открыл старое вложение и внёс правки в него. Можно спросить, как он обычно находит последнюю версию. Нужны ли ему уведомления, он пока не говорил."
    ],
    "tags": [
      "Разговор по телефону",
      "вопросы"
    ],
    "difficulty": 1
  },
  {
    "slug": "phone-one-question",
    "name": "Одно уточнение за раз",
    "summary": "Короткое «да» в ответ на два вопроса легко принять за два решения. Разбери, что человек уже подтвердил и какую деталь ещё стоит уточнить.",
    "lesson": "Что именно подтвердил клиент?",
    "paragraphs": [
      "«В среду удобно? Адрес прежний?» Если в трубке прозвучало одно короткое «да», продавцу легко отметить сразу две галочки. К какой части вопроса относился ответ, по одному слову неясно.",
      "«Понял» может означать «я услышал». Ты назвал стоимость выезда, а человек ответил «ясно». Он услышал цену. Согласие оформить выезд можно будет зафиксировать, когда он действительно его даст.",
      "Один вопрос даёт ясный ответ. Если для заказа важны и время, и адрес, спроси про время, выдержи паузу и выслушай ответ. Затем уточни адрес.",
      "Повтори только спорную деталь. Если клиент сам назвал точный адрес, используй его. Переспрашивать всё подряд утомительно. Вернись к той части, которая осталась без ответа."
    ],
    "practice": "Перечитай запись о звонке. Для каждой назначенной встречи, суммы и даты найди реплику покупателя, на которую опирался. Вернись только к тому пункту, который он оставил открытым.",
    "exampleTitle": "Два вопроса и одно уточнение",
    "exampleParagraphs": [
      "Продавец. «Вам удобно в среду? И подтверждение прислать на рабочую почту?»",
      "Клиент. «Да, на рабочую, пожалуйста».",
      "Почта уже ясна. Если записать ещё и встречу на среду, в календаре появится дата, которую клиент мог даже не расслышать.",
      "Продавец. «Хорошо, письмо отправлю на рабочую. А в среду вам подойдёт встретиться?»",
      "Клиент отвечает «В среду я в разъездах. Давайте в четверг». Среда не подходит. Если тебе удобно встретиться в четверг, подтверди это перед отправкой письма."
    ],
    "tags": [
      "Разговор по телефону",
      "подтверждение"
    ],
    "difficulty": 1
  },
  {
    "slug": "phone-price-objection",
    "name": "Разбор возражения «дорого»",
    "summary": "У другой компании дешевле, у покупателя есть лимит или ему непонятна доплата. Выясни, о чём идёт разговор, прежде чем считать скидку.",
    "lesson": "Что клиент имеет в виду под словом «дорого»?",
    "paragraphs": [
      "Ты назвал цену и услышал «дороговато». В этот момент хочется сразу заговорить о скидке. Но клиент мог сравнить две сметы, упереться в лимит или просто не понять, зачем ему доплата. Для каждого случая нужен свой ответ.",
      "Есть другая цена для сравнения. «В мастерской рядом насчитали меньше». Выясни, что входит в обе суммы. Одна мастерская могла посчитать только сам замок, другая включила ещё и установку.",
      "Есть предел расходов. «На всё вместе выделено пятнадцать тысяч». Посчитай полную стоимость подходящего варианта и сравни её с лимитом.",
      "Неясно, за что доплачивать. «Мы заканчиваем в шесть. Зачем нам ночная поддержка?» Человек объясняет, какая часть предложения вызывает сомнение. Можно разобраться, нужна ли она ему вообще."
    ],
    "practice": "Когда причины пока не видно, спроси: «Что в расчёте для вас оказалось неожиданным?» Если человек сам назвал сумму или лишнюю услугу, начни с этой детали. Сэкономленный вопрос тоже помогает разговору.",
    "exampleTitle": "Одна сумма, два разных ответа",
    "exampleParagraphs": [
      "Аренда зала стоит 1 800 рублей за час, проектор входит в цену. Обоим клиентам нужен проектор для показа слайдов.",
      "Первый клиент. «Дороговато. В соседнем зале называют 1 400 за час».",
      "Сравнение уже прозвучало. «В тех 1 400 проектор тоже входит?» Ответ поможет сопоставить стоимость часа с нужным оборудованием.",
      "Второй клиент. «Дороговато. У нас по смете максимум 1 400 в час вместе с оборудованием».",
      "Лимит уже известен. Если есть меньший зал, уточни, сколько человек придёт, и посчитай его стоимость целиком. Если под этот лимит ничего нет, так и скажи."
    ],
    "tags": [
      "Разговор по телефону",
      "цена"
    ],
    "difficulty": 2
  },
  {
    "slug": "phone-mutual-step",
    "name": "Договорённость двух сторон",
    "summary": "Отправить письмо можешь ты сам. Чтобы понять, как продолжится разговор, выясни, что покупатель собирается сделать с этим письмом.",
    "lesson": "О чём вы договорились к концу звонка?",
    "paragraphs": [
      "«Хорошо поговорили, вышлю предложение». Завтра по такой заметке трудно понять, ждёт ли кто-нибудь твоего письма и что с ним собирается делать. Полезно различать твоё обещание и шаг, о котором вы договорились с клиентом.",
      "Твоё действие. «Сегодня пришлю расчёт». Это обещание можно выполнить самому. Пока по нему нельзя судить, будет ли клиент рассматривать предложение.",
      "Согласованный шаг. «Пришлите расчёт сегодня. Завтра я сравню два варианта на планёрке и напишу, какой берём в работу». Понятно, что сделает каждая сторона и для какого решения нужен расчёт.",
      "Время или событие. Иногда точный час ещё неизвестен. «После замера я пришлю ширину проёма» тоже даёт ориентир. Важны конкретное действие и момент, когда его можно ждать."
    ],
    "practice": "Запиши отдельно своё обещание и слова клиента о его действии. Если вторая строка пока пуста, оставь её открытой. Клиент может попросить время и сам вернуться к вопросу.",
    "exampleTitle": "Что стоит за просьбой «пришлите описание»",
    "exampleParagraphs": [
      "Первый клиент. «Пришлите описание на почту. Если заинтересует, сами напишем».",
      "У тебя есть ясная задача — отправить описание. Клиент оставил дальнейший контакт за собой. Дата обсуждения пока открыта.",
      "Второй клиент. «Пришлите описание на почту. Я приложу его к заявке на закупку в четверг. В пятницу позвоните, скажу, приняли ли заявку».",
      "Письмо то же, но теперь есть следующий шаг. Клиент назвал действие со своей стороны и объяснил, зачем нужен звонок в пятницу. Заявку ещё могут отклонить, поэтому покупку фиксировать рано."
    ],
    "tags": [
      "Разговор по телефону",
      "договорённость"
    ],
    "difficulty": 1
  },
  {
    "slug": "phone-current-process",
    "name": "Как клиент справляется сегодня",
    "summary": "Просьба о конкретной функции часто скрывает повседневную работу. Разбери один привычный процесс и узнай, что человек хотел бы сохранить.",
    "lesson": "Что клиент уже делает своими силами?",
    "paragraphs": [
      "«Нам нужна онлайн-запись». По этой фразе уже можно перечислить функции сервиса. А выбрать подходящую пока трудно. Один салон хочет принимать заявки ночью. Другой работает только по телефону, зато устал трижды переписывать фамилию клиента.",
      "Начни с действия, для которого покупают продукт. Кто его выполняет сегодня? Чем пользуется? Иногда обходной способ вполне удобен. Спроси, какую его часть хотелось бы сохранить при переходе."
    ],
    "practice": "Попроси провести тебя от заявки до результата. В истории с обедами полезно узнать, кто собирает заказы и кто читает список. У двух участников одного процесса могут быть разные требования.",
    "exampleTitle": "Как заказы попадают на кухню",
    "exampleParagraphs": [
      "Клиент. «У вас есть приложение для предзаказа обедов?»",
      "Продавец. «Есть. А как заказ сейчас доходит до повара?»",
      "Клиент. «Офисы пишут мне в чат. Я собираю один список к одиннадцати. Повару с листа удобно, а мне приходится разбирать сообщения во время завтрака».",
      "Теперь понятно, чью работу стоит упростить. Управляющей нужен способ собрать заявки к определённому часу. Прежде чем предлагать планшет повару, стоит проверить, сможет ли она по-прежнему печатать общий список."
    ],
    "tags": [
      "Задача клиента",
      "процесс"
    ],
    "difficulty": 1
  },
  {
    "slug": "phone-first-break",
    "name": "Поиск первого сбоя",
    "summary": "Когда известен только результат, восстанови последовательность действий. Момент, где всё впервые пошло иначе, подскажет, что проверить.",
    "lesson": "На каком шаге всё пошло иначе?",
    "paragraphs": [
      "«Клиент опять не получил заказ» — это конец истории. Для подбора решения нужен момент, когда привычный порядок нарушился. Иногда заказ забыли собрать. Иногда он был готов, но уведомление ушло на старый номер.",
      "Восстанови короткую цепочку по действиям. С чего началось? Что человек увидел дальше? Если одно звено он помнит со слов коллеги, оставь причину открытой, пока её можно только предположить."
    ],
    "practice": "Спроси, что человек видел сам. В истории с напоминанием нажатая кнопка, запись об отправке и полученное сообщение означают три разные вещи. Уточняй то звено, от которого зависит решение.",
    "exampleTitle": "Куда ушло напоминание",
    "exampleParagraphs": [
      "Клиент. «Вчера наш пациент опять не пришёл. Наверное, забыл».",
      "Продавец. «Как в этот раз подтверждали запись?»",
      "Клиент. «Я нажала кнопку отправки. Потом пациент сам позвонил. Сверили номер — в карточке остался старый».",
      "Администратор нажала кнопку отправки. Дошло ли сообщение и почему пациент пропустил запись, ещё предстоит выяснить. Для следующего напоминания нужен верный номер."
    ],
    "tags": [
      "Задача клиента",
      "диагностика"
    ],
    "difficulty": 2
  },
  {
    "slug": "phone-cost-of-delay",
    "name": "Цена одной задержки",
    "summary": "Выясни, кто ждал, что пришлось переделать и сколько времени это заняло. Так клиент сможет оценить последствия на собственных цифрах.",
    "lesson": "Во что обходится одна задержка?",
    "paragraphs": [
      "У двух мастерских запчасть приехала на день позже. В первой мастер взял другую машину и закончил смену по плану. Во второй подъёмник остался занят, а следующую запись пришлось перенести. Срок задержки один, цена проблемы разная.",
      "Сначала спроси, как задержка изменила планы клиента. Если нужны цифры, уточни единицу и период. Двадцать минут одного сотрудника и двадцать минут всей смены дадут разные оценки. Для суммы за месяц нужна ещё частота таких случаев."
    ],
    "practice": "Попроси назвать единицу расчёта. Полчаса работы одного мастера можно записать сразу. Чтобы получить оценку за неделю, понадобится ещё число похожих случаев за эту неделю.",
    "exampleTitle": "Кто ждал отчёт",
    "exampleParagraphs": [
      "Клиент. «На исправление отчёта ушло полчаса».",
      "Продавец. «Что в эти полчаса происходило у тех, кто его ждал?»",
      "Клиент. «Я исправляла одна. Начальник пока читал другие документы. Встречу начали вовремя».",
      "Можно записать полчаса работы одного человека. Время начальника и срыв встречи в расчёт не входят. Насколько часто встречается такая правка, пока неизвестно."
    ],
    "tags": [
      "Задача клиента",
      "последствия"
    ],
    "difficulty": 2
  },
  {
    "slug": "phone-trade-off",
    "name": "Выбор между двумя условиями",
    "summary": "Если покупателю одинаково важны срок, цена и исполнение, покажи реальный выбор. Из его ответа станет ясно, чем он готов поступиться в этом заказе.",
    "lesson": "Чем клиент готов поступиться?",
    "paragraphs": [
      "Покупатель может назвать цену, цвет и срок одинаково важными, пока всё это есть в одном варианте. Разница проявляется, когда приходится выбирать. Обязательное условие отсеивает предложение. Пожелание помогает выбрать среди подходящих.",
      "Если клиент назвал границу, уточни, к чему она относится. «До пятницы» может означать получить счёт, забрать товар или уже начать им пользоваться. Покажи реальную развилку и оставь человеку возможность отклонить оба варианта."
    ],
    "practice": "Перед тем как предлагать развилку, убедись, что оба варианта действительно доступны. После ответа повтори последствие выбора: «Тогда берём глянцевую, чтобы монтажник смог установить её в четверг?»",
    "exampleTitle": "В четверг смонтируют вывеску",
    "exampleParagraphs": [
      "Клиент. «Хочу матовую табличку. В четверг утром монтажник уже будет у двери».",
      "Продавец. «Матовая будет в пятницу, глянцевая в среду. Какой вариант вам подойдёт?»",
      "Клиент. «Тогда глянцевая. Монтажника второй раз звать дороже».",
      "Только теперь ясно, что монтаж к четвергу важнее покрытия. Сделай пометку для этого заказа. Если в следующий раз у клиента будет запас времени, выбор может измениться."
    ],
    "tags": [
      "Задача клиента",
      "приоритеты"
    ],
    "difficulty": 2
  },
  {
    "slug": "phone-check-understanding",
    "name": "Короткая сверка задачи",
    "summary": "Перед подбором перескажи цель покупки и важное условие. Оставь место для поправки, которая может изменить комплектацию или расчёт.",
    "lesson": "Как проверить, что ты понял заказчика?",
    "paragraphs": [
      "Перед подбором коротко верни клиенту его задачу. Обычно хватает двух деталей — для чего нужна покупка и при каком условии она подойдёт. Цену, модель или срок, о которых ты пока только догадываешься, лучше спросить отдельно.",
      "Оставь место для поправки. Простое «да» на длинный список легко отнести только к последней фразе. Если поправка пришла, повтори изменённую деталь и используй её в следующем действии."
    ],
    "practice": "Вместо общего «Всё верно?» попроси уточнить, что потребуется на месте. Если клиент поправил тебя, покажи, где именно поправка изменит твой подбор.",
    "exampleTitle": "Для кого готовят зал",
    "exampleParagraphs": [
      "Клиент. «Мы учим новых кассиров. Зал на двенадцать мест нужен на два утра. Столы будем двигать для работы в парах».",
      "Продавец. «Два утра, двенадцать человек и подвижные столы. Что я упустил?»",
      "Клиент. «Участников десять. Ещё два места нужны ведущим, им нужен отдельный стол».",
      "Число мест осталось тем же, а расстановка изменилась. В запрос площадке теперь попадут десять мест для работы в парах и отдельный стол на двоих."
    ],
    "tags": [
      "Задача клиента",
      "уточнение"
    ],
    "difficulty": 1
  },
  {
    "slug": "phone-fit-for-use",
    "name": "Проверка в условиях клиента",
    "summary": "Цифра из каталога отвечает только на один вопрос. Сверь её с реальными условиями использования, прежде чем обещать, что вариант подойдёт.",
    "lesson": "Как проверить, что вариант подойдёт?",
    "paragraphs": [
      "Покупатель ищет зал на 18 человек. В каталоге на фотографии 20 стульев. Кажется, зал подходит. Но люди будут сидеть за столами с ноутбуками, а 20 мест помещаются только рядами. Одна цифра ответила на другой вопрос.",
      "Сверяй условия в той обстановке, где клиент будет пользоваться покупкой. Для каждого важного пункта возможны три ответа — подходит, не подходит или надо проверить. Если чего-то не знаешь, скажи, что именно уточнишь, прежде чем рекомендовать вариант."
    ],
    "practice": "Раздели проверку на три короткие записи: что уже подходит, что исключает вариант и какой размер или документ ещё нужен. По последней записи договорись, кто принесёт недостающие данные.",
    "exampleTitle": "Поместятся ли коробки в машину",
    "exampleParagraphs": [
      "Клиент. «У нас восемь плоских коробок. Самая длинная — 140 см. Кладём вдоль кузова, ставить на ребро нельзя».",
      "Продавец. «В коротком фургоне длина пола 130 см. В длинном — 180. Проверю ещё, сколько места между арками, чтобы коробки легли плашмя».",
      "По длине пола длинный фургон проходит. Сверь ширину самой широкой коробки с проёмом и расстоянием между арками. Проверь, поместятся ли все восемь коробок плашмя. Если сложишь их стопкой, хватит ли высоты кузова? По одному слову «длинный» обещать перевозку рано."
    ],
    "tags": [
      "Подбор решения",
      "подбор"
    ],
    "difficulty": 2
  },
  {
    "slug": "phone-demonstrate-benefit",
    "name": "Демонстрация на одном заказе",
    "summary": "Покажи знакомую клиенту задачу от исходного документа до результата. Покупатель увидит, какое действие станет проще и при каких условиях.",
    "lesson": "Как показать пользу, которую можно проверить?",
    "paragraphs": [
      "Возьми один его рабочий случай, назови действие с продуктом и покажи, что получится в конце.",
      "Отдели эффект самой функции от результата, который зависит от людей. Напоминание может вовремя показать срок. Успеют ли коллеги выполнить работу, зависит ещё и от них. Проверить полезность напоминания можно уже на одном знакомом клиенту заказе."
    ],
    "practice": "Перед показом спроси, кто будет выполнять эту операцию. Для проверки поиска акта пригодится доступ бухгалтера. В конце предложи человеку самостоятельно найти файл на примере другого заказа.",
    "exampleTitle": "Где лежит подписанный акт",
    "exampleParagraphs": [
      "Клиент. «Бухгалтер просит подписанный акт, а я пересматриваю всю переписку».",
      "Продавец. «Давайте на вашем примере. В карточке заказа откроем вкладку “Документы”. Сюда можно положить подписанный файл. В следующий раз бухгалтер найдёт его по номеру заказа».",
      "Клиент. «А у бухгалтера будет доступ?»",
      "Это условие выгоды. Продавцу стоит проверить права бухгалтера и показать поиск с его уровнем доступа. Демонстрация из учётной записи администратора ещё не решает задачу клиента."
    ],
    "tags": [
      "Подбор решения",
      "демонстрация"
    ],
    "difficulty": 2
  },
  {
    "slug": "phone-total-cost",
    "name": "Полная цена заказа",
    "summary": "Когда клиент спрашивает, сколько приготовить, собери обязательные платежи и отдельно посчитай возвратный залог. Назови обе суммы и условия возврата.",
    "lesson": "Сколько клиент заплатит за свой заказ?",
    "paragraphs": [
      "«От 900 рублей за день» может быть точной ценой проката и плохим ответом на вопрос «Сколько мне приготовить к выдаче?». Клиенту важны срок аренды, обязательные платежи и сумма, которая вернётся после сдачи.",
      "Выясни, за что считают цену и какой объём нужен. Собери обязательную часть. Добровольные услуги назови отдельно. Если есть возвратный залог, различай две суммы — сколько человек заплатит за услугу и сколько денег понадобится при получении."
    ],
    "practice": "Проверь, сможет ли покупатель по твоему ответу подготовиться к выдаче и понять свой итоговый расход. Если обязательная доплата пока неизвестна, назови, от чего она зависит и когда ты её уточнишь.",
    "exampleTitle": "Аренда проектора на два дня",
    "exampleParagraphs": [
      "Клиент. «Беру с субботы до понедельника на двое суток. На сайте 900 рублей в сутки. Сколько денег нужно при получении?»",
      "Продавец. «За два дня аренды 1 800 рублей. Ещё 3 000 оставляете в залог. При выдаче получится 4 800 рублей. Если вернёте комплект в срок и без повреждений, залог вернём полностью».",
      "В ответе есть сумма к выдаче и условия возврата. Фраза «прокат стоит 4 800» завысила бы расход, а просто «1 800» оставило бы клиента без нужной суммы на месте."
    ],
    "tags": [
      "Подбор решения",
      "цена"
    ],
    "difficulty": 1
  },
  {
    "slug": "phone-same-basket",
    "name": "Сравнение на одном объёме",
    "summary": "Приведи два предложения к заказу одного клиента. Фиксированный платёж и цена за единицу могут поменять выбор при другом объёме.",
    "lesson": "Как сравнить два предложения на одном заказе?",
    "paragraphs": [
      "Два тарифа трудно сравнить на слух, если один продавец называет цену за место, а другой — за всю команду. Сначала возьми один и тот же заказ клиента. Посчитай оба варианта на этот объём и проверь обязательные условия.",
      "Потом назови разницу по тому, что для человека важно. Иногда вывод меняется с объёмом. Достаточно показать сегодняшнюю ситуацию и тот случай, когда выбор стоит пересмотреть. Причину выбора сможет повторить сам клиент."
    ],
    "practice": "Сначала посчитай обычный заказ покупателя. Затем возьми второй объём, который он действительно ожидает. Назови, в каком из этих случаев стоит вернуться к выбору тарифа.",
    "exampleTitle": "Печать десяти или тридцати страниц",
    "exampleParagraphs": [
      "Клиент. «Печатаю раз в месяц, обычно страниц десять. Но в декабре будет тридцать».",
      "Продавец. «В первом месте берут по 12 рублей за страницу. Во втором — 100 рублей за заказ и по 5 за страницу. Для десяти выйдет 120 и 150. Для тридцати — 360 и 250».",
      "У второго места ниже цена страницы, но есть плата за заказ. Если сроки и качество подходят у обоих, для обычного месяца дешевле первое, для декабрьского заказа — второе."
    ],
    "tags": [
      "Подбор решения",
      "сравнение"
    ],
    "difficulty": 2
  },
  {
    "slug": "phone-thinking-time",
    "name": "Уточнение после «я подумаю»",
    "summary": "Один спокойный вопрос помогает понять, нужна ли покупателю проверка, материал для коллеги или время без следующего звонка.",
    "lesson": "Клиент сказал «я подумаю». Что дальше?",
    "paragraphs": [
      "«Я подумаю» может означать, что у человека остался вопрос, что решение зависит от другого участника или что он хочет закончить разговор. По одной фразе выбрать подходящий ответ нельзя.",
      "Если клиент готов продолжить, задай один спокойный вопрос о том, что он хочет обдумать. Дальше важны его слова. На вопрос можно дать факт или проверку. Для согласования — материал, который попросили. При прямом отказе разговор можно завершить."
    ],
    "practice": "Предложи помощь, которую можно принять или отклонить: «Остался вопрос, который вам было бы полезно проверить сейчас?» Если человек хочет завершить разговор, поблагодари за ответ.",
    "exampleTitle": "Два покупателя берут паузу",
    "exampleParagraphs": [
      "Клиент. «Подумаю. Старая крышка у меня с круглым креплением, не уверен, что новая встанет».",
      "Продавец. «Пришлите фото крепления, если удобно. Сверю его со схемой и скажу, совместимы ли они».",
      "Здесь пауза связана с проверяемой деталью. У другого покупателя решение уже принято. «Совместимость я уже проверил. Мы отменили замену в этом месяце. Возвращаться к заказу не надо», — говорит он. Дополнительный чертёж не даст ему повода менять план."
    ],
    "tags": [
      "Подбор решения",
      "возражения"
    ],
    "difficulty": 1
  },
  {
    "slug": "phone-ready-step",
    "name": "Шаг по готовности покупателя",
    "summary": "За просьбой прислать договор может стоять согласование условий или готовность оформить заказ. Уточни назначение документа и отправь подходящую версию.",
    "lesson": "На какой шаг готов покупатель?",
    "paragraphs": [
      "«Мне нравится, пришлите договор». Можно решить, что осталось получить подпись. Но для одного покупателя это просьба подготовить сделку, а для другого — показать юристу спорный пункт. Один и тот же документ служит разным целям.",
      "Спроси, что человек собирается сделать с документом. По ответу подбери ближайший шаг. Если до покупки ему нужно проверить одну деталь, помоги провести эту проверку. Если он выбрал товар и просит выставить счёт, переходи к оформлению."
    ],
    "practice": "Проверь, какой вопрос покупатель сможет решить с твоим письмом. Для обсуждения отмены брони ему пригодится образец и конкретный пункт. Реквизиты понадобятся, когда он попросит оформить бронь.",
    "exampleTitle": "Для чего понадобился договор",
    "exampleParagraphs": [
      "Клиент. «Пришлите ваш договор на прокат оборудования».",
      "Продавец. «Прислать образец, чтобы посмотреть условия, или уже заполнить на вашу компанию?»",
      "Клиент. «Пока образец. У нас часто меняются даты съёмки. Продюсер хочет посмотреть, до какого дня можно отменить бронь».",
      "Продюсеру пригодится образец с отмеченным пунктом об отмене. Если клиенту подойдут условия и он решит бронировать, попроси реквизиты."
    ],
    "tags": [
      "После звонка",
      "готовность"
    ],
    "difficulty": 1
  },
  {
    "slug": "phone-owner-deadline",
    "name": "Исполнитель и срок следующего шага",
    "summary": "Вместо расплывчатого «свяжемся» согласуй, кто начнёт, по какому каналу и к какому моменту. Учти время на действие второй стороны.",
    "lesson": "Кто сделает следующий шаг и когда?",
    "paragraphs": [
      "«Свяжемся в четверг» звучит определённо, пока в четверг оба не начинают ждать звонка друг от друга. Хорошую договорённость легко проверить. Положив трубку, каждый знает, что ему делать и к какому моменту.",
      "Иногда вместо точного часа удобнее событие. Например, мастер пришлёт размер после замера, а продавец в течение часа посчитает цену. Если важно успеть к определённой дате, проверь, хватит ли времени и на первую, и на вторую часть."
    ],
    "practice": "Мысленно открой календарь на утро после звонка. Кто ждёт сообщение, кому писать первым и что делать, если размеры ещё не пришли? Если ответы различаются, уточни договорённость до прощания.",
    "exampleTitle": "Пауза между примеркой и раскроем",
    "exampleParagraphs": [
      "Клиент. «В среду вечером примерка. От раскройщика мне нужна итоговая цена к десяти утра в четверг».",
      "Продавец. «К десяти посчитаю, если получу размеры до девяти утра в четверг. Кто их пришлёт?»",
      "Клиент. «Я отправлю вам в этот чат в среду до восьми вечера».",
      "Продавец. «Тогда жду размеры здесь. По ним посчитаю и пришлю цену в этот же чат в четверг до десяти».",
      "Появилось два срока. В среду продавец может проверить, пришли ли размеры, а в четверг заказчик знает, когда ждать расчёт."
    ],
    "tags": [
      "После звонка",
      "срок"
    ],
    "difficulty": 1
  },
  {
    "slug": "phone-scope-of-no",
    "name": "Границы отказа",
    "summary": "Уточни, от какой части предложения отказался покупатель. Он может убрать дополнительную услугу, сохранить заказ или попросить прекратить контакт.",
    "lesson": "От чего именно отказался клиент?",
    "paragraphs": [
      "После «нет, спасибо» вспомни, что именно ты только что предложил. Это может быть доплата за монтаж, встреча завтра или весь заказ. Иногда можно просто принять ответ и продолжить с уже выбранной услугой. Если граница непонятна и человек готов говорить, уточни её один раз.",
      "Просьбу прекратить звонки учти буквально. Когда покупатель сам обозначил допустимый контакт, сохрани его условия — по какому вопросу, каким способом и в каком случае можно связаться."
    ],
    "practice": "Сопоставь отказ с последним предложением. Если клиент сам точно назвал, что убрать и что оставить, достаточно подтвердить новый состав заказа. Просьбу прекратить звонки зафиксируй сразу.",
    "exampleTitle": "Клиент отказался от сборки",
    "exampleParagraphs": [
      "Клиент. «Сборку уберите, пожалуйста. Соберу с братом. Доставку на субботу оставьте».",
      "Продавец. «Хорошо, вычёркиваю сборку. Адрес доставки тот же?»",
      "Клиент. «Да, и домофон теперь работает».",
      "Здесь не требуется выяснять причины отказа или отменять весь заказ. Клиент уточнил состав покупки и сохранил доставку."
    ],
    "tags": [
      "После звонка",
      "отказ"
    ],
    "difficulty": 2
  },
  {
    "slug": "phone-handover-note",
    "name": "Заметка для следующего продавца",
    "summary": "Оставь коллеге факты, условие решения и ближайшее действие. По такой записи он сможет продолжить разговор с того места, где вы остановились.",
    "lesson": "Что написать в карточке после звонка?",
    "paragraphs": [
      "Представь, что завтра клиента встретит другой продавец. В карточке написано «Всё понравилось, клиент тёплый». Коллега не знает, какую комплектацию показать, кто примет решение и что покупателю уже пообещали.",
      "Запиши слова или действия, по которым можно продолжить разговор. Укажи условие решения и того, кто сделает ближайший шаг. Если сведения переданы со слов заказчика, сохрани это в записи. Так чужое предположение не превратится в подтверждение от мастера или бухгалтерии."
    ],
    "practice": "Прочти запись глазами сменщика. Может ли он понять, кто кому напишет, на каком основании и чего ещё никто не обещал? Слова третьего лица сохрани с указанием, от кого они известны.",
    "exampleTitle": "Что увидит сменщик",
    "exampleParagraphs": [
      "Клиент. «Бухгалтер сказала, что в пятницу посмотрит счёт. Я уточню у неё в понедельник и сам вам напишу».",
      "Продавец. «Хорошо, жду вашего сообщения».",
      "Запись «Оплата в пятницу, перезвонить в понедельник» добавляет два обещания. Для сменщика достаточно трёх строк. «Со слов клиента, бухгалтер посмотрит счёт в пятницу. В понедельник клиент сам уточнит у неё результат и напишет нам. Дату оплаты пока не назвал»."
    ],
    "tags": [
      "После звонка",
      "запись"
    ],
    "difficulty": 1
  },
  {
    "slug": "phone-follow-through",
    "name": "Возврат с обещанным ответом",
    "summary": "До согласованного срока сверь свой ответ с вопросом клиента. Если часть сведений задерживается, сообщи проверенную часть и назначь время следующего сообщения.",
    "lesson": "Как вернуться с тем, что обещал?",
    "paragraphs": [
      "Если ты обещал к трём прислать цену с подъёмом, письмо со ссылкой на общий прайс не закроет вопрос. Перед отправкой сверь обещание с тем, что получит человек. Есть ли нужная сумма, учтён ли этаж, откроется ли вложение?",
      "Бывает, к сроку готова только часть ответа. Свяжись по согласованному каналу до истечения срока. Скажи, что уже проверил, чего ждёшь и когда сообщишь, что удалось узнать. Обещать время следующего сообщения можно и тогда, когда время ответа поставщика тебе неизвестно."
    ],
    "practice": "Перед отправкой открой файл, перепроверь состав цены и посмотри на часы. Если внешний ответ задерживается, выбери срок обновления, который зависит от тебя и о котором ты сможешь напомнить сам.",
    "exampleTitle": "Не пришёл ответ перевозчика",
    "exampleParagraphs": [
      "Клиент. «К четырём пришлите итог за шкаф с подъёмом. После четырёх встречаюсь с хозяйкой квартиры».",
      "Продавец. «Сейчас 15:40. Сам шкаф стоит 18 000, доставку подтвердили за 900. По подъёму перевозчик ещё проверяет лестницу. К четырём напишу вам, что удалось выяснить».",
      "Даже если перевозчик задержится, продавец может написать к четырём и сообщить, что уже известно. Сумму 18 900 можно назвать стоимостью шкафа с доставкой. Для полной стоимости по-прежнему нужна цена подъёма."
    ],
    "tags": [
      "После звонка",
      "обратная связь"
    ],
    "difficulty": 1
  }
]
$articles$::jsonb) WITH ORDINALITY AS course(article, ordinality)
LEFT JOIN "Skills" skill ON skill."OrganizationId" IS NULL AND skill."IconicName" = 'sales-basics'
LEFT JOIN LATERAL (
    SELECT l."Id" FROM "Lessons" l JOIN "Topics" t ON t."Id" = l."TopicId"
    WHERE t."SkillId" = skill."Id" AND l."OrganizationId" IS NULL AND NOT l."IsArchived"
      AND l."Title" = article->>'lesson'
    ORDER BY t."OrderInSkill", l."OrderInTopic", l."Id" LIMIT 1
) source ON true
ON CONFLICT DO NOTHING;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261202090000_AddPhoneCourseTechniques', '9.0.4');

ALTER TABLE "ProgramEnrollments" ADD "GuidebookProgramVersionIds" uuid[] NOT NULL DEFAULT ('{}'::uuid[]);

UPDATE "ProgramEnrollments"
   SET "GuidebookProgramVersionIds" = ARRAY["PreviousProgramVersionId"]
 WHERE "PreviousProgramVersionId" IS NOT NULL;

CREATE FUNCTION keep_guidebook_program_versions() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF OLD."ProgramVersionId" <> NEW."ProgramVersionId"
       AND NOT (OLD."ProgramVersionId" = ANY(OLD."GuidebookProgramVersionIds")) THEN
        NEW."GuidebookProgramVersionIds" := array_append(OLD."GuidebookProgramVersionIds", OLD."ProgramVersionId");
    END IF;
    RETURN NEW;
END;
$$;

CREATE TRIGGER keep_guidebook_program_versions
BEFORE UPDATE OF "ProgramVersionId" ON "ProgramEnrollments"
FOR EACH ROW EXECUTE FUNCTION keep_guidebook_program_versions();

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261202154743_KeepReceivedProgramVersions', '9.0.4');

ALTER TABLE "Topics" ADD "IsArchived" boolean NOT NULL DEFAULT FALSE;

ALTER TABLE "Skills" ADD "IsArchived" boolean NOT NULL DEFAULT FALSE;

ALTER TABLE "Lessons" ADD "CoursePosition" integer;

CREATE TABLE "CourseIntroductions" (
    "OrganizationId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    CONSTRAINT "PK_CourseIntroductions" PRIMARY KEY ("OrganizationId", "UserId")
);

CREATE UNIQUE INDEX "IX_Lessons_CoursePosition" ON "Lessons" ("CoursePosition") WHERE "CoursePosition" IS NOT NULL;

ALTER TABLE "Lessons" ADD CONSTRAINT "CK_Lessons_CoursePosition" CHECK ("CoursePosition" IS NULL OR ("OrganizationId" IS NULL AND "CoursePosition" BETWEEN 1 AND 20));

ALTER TABLE "CourseIntroductions" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "CourseIntroductions" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "CourseIntroductions_tenant_isolation" ON "CourseIntroductions";

CREATE POLICY "CourseIntroductions_tenant_isolation" ON "CourseIntroductions"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

DO $publish$
DECLARE
    course_id uuid;
    topic_id uuid;
    lesson_id uuid;
    block record;
    lesson record;
BEGIN
    SELECT "Id" INTO course_id FROM "Skills"
    WHERE "OrganizationId" IS NULL AND "IconicName" = 'sales-basics';
    IF course_id IS NULL THEN
        course_id := '9a328b5d-e45b-4bb5-a326-3aca15c96412';
        INSERT INTO "Skills" ("Id", "IconicName", "OrderInTree", "Stage", "Title")
        VALUES (course_id, 'sales-basics', 1, 'preparation', 'Обучение by Sellevate');
    ELSE
        UPDATE "Skills" SET "Title" = 'Обучение by Sellevate' WHERE "Id" = course_id;
    END IF;

    FOR block IN SELECT * FROM jsonb_array_elements($blocks$[
  {
    "id": "f2179726-4422-4073-912f-22d73569001c",
    "slug": "sales-basics-phone-conversation",
    "title": "Вести разговор по телефону",
    "lessons": [
      {
        "id": "11be63d2-95a2-4524-944b-bf7153e1d25b",
        "title": "Когда преимущество становится выгодой"
      },
      {
        "id": "79a83f2a-b74d-467f-92dc-3d92d478577b",
        "title": "Что было в последний раз?"
      },
      {
        "id": "d1096168-d8cb-4ed8-809f-ebc110870d0a",
        "title": "Что именно подтвердил клиент?"
      },
      {
        "id": "95ee7a3d-16cc-4460-b822-f475c6bb638d",
        "title": "Что клиент имеет в виду под словом «дорого»?"
      },
      {
        "id": "89ca9a9b-dd36-4038-852c-8c2223b2d66f",
        "title": "О чём вы договорились к концу звонка?"
      }
    ]
  },
  {
    "id": "631ea546-cef6-4415-a8e7-36b27b074475",
    "slug": "sales-basics-customer-needs",
    "title": "Понять, что важно клиенту",
    "lessons": [
      {
        "id": "40ada3e2-8a4d-460b-99f5-1efa4e5b27c2",
        "title": "Что клиент уже делает своими силами?"
      },
      {
        "id": "e60e75a4-a434-4ebd-90e1-a90f654719d5",
        "title": "На каком шаге всё пошло иначе?"
      },
      {
        "id": "a2001bd4-10da-450e-9cb6-d7d6faf65d86",
        "title": "Во что обходится одна задержка?"
      },
      {
        "id": "38171127-5182-4729-9fe6-473b72038e98",
        "title": "Чем клиент готов поступиться?"
      },
      {
        "id": "791ab7de-c25d-473c-a97b-b0211004edbf",
        "title": "Как проверить, что ты понял заказчика?"
      }
    ]
  },
  {
    "id": "54369533-41e0-4ed6-895f-35805e6b2f78",
    "slug": "sales-basics-solution",
    "title": "Предложить подходящее решение",
    "lessons": [
      {
        "id": "4e1a0377-b9dd-4e1f-8c50-93d02702e031",
        "title": "Как проверить, что вариант подойдёт?"
      },
      {
        "id": "80811822-831f-4f56-bb2d-edb64913a892",
        "title": "Как показать пользу, которую можно проверить?"
      },
      {
        "id": "33e7cd83-c9cf-4bc4-b563-d46027ead38c",
        "title": "Сколько клиент заплатит за свой заказ?"
      },
      {
        "id": "53a7eef1-a3e9-4e9d-8475-f5a5d0b5a898",
        "title": "Как сравнить два предложения на одном заказе?"
      },
      {
        "id": "d5f65f28-f639-490b-8fb1-6084b70d4a18",
        "title": "Клиент сказал «я подумаю». Что дальше?"
      }
    ]
  },
  {
    "id": "88e6f9e8-20cd-432f-a88b-640055556dea",
    "slug": "sales-basics-call-follow-up",
    "title": "Завершить звонок и выполнить обещанное",
    "lessons": [
      {
        "id": "ee259b59-0c06-429c-9ab3-dabf16863f1d",
        "title": "На какой шаг готов покупатель?"
      },
      {
        "id": "fb50285e-9636-4141-9858-a52f2d5a2350",
        "title": "Кто сделает следующий шаг и когда?"
      },
      {
        "id": "1e0acd63-607f-4515-87d6-a56c14638725",
        "title": "От чего именно отказался клиент?"
      },
      {
        "id": "39d3b43c-b83a-4e81-9c49-f5f16b5e06b2",
        "title": "Что написать в карточке после звонка?"
      },
      {
        "id": "dd3c00bf-98e4-4323-8aed-14900ee1af88",
        "title": "Как вернуться с тем, что обещал?"
      }
    ]
  }
]
$blocks$::jsonb) WITH ORDINALITY AS b(data, n)
    LOOP
        SELECT "Id" INTO topic_id FROM "Topics"
        WHERE "OrganizationId" IS NULL AND "IconicName" = block.data->>'slug';
        IF topic_id IS NULL THEN
            topic_id := (block.data->>'id')::uuid;
            INSERT INTO "Topics" ("Id", "SkillId", "IconicName", "Title", "OrderInSkill")
            VALUES (topic_id, course_id, block.data->>'slug', block.data->>'title', block.n);
        ELSE
            UPDATE "Topics" SET "SkillId" = course_id, "Title" = block.data->>'title', "OrderInSkill" = block.n
            WHERE "Id" = topic_id;
        END IF;

        FOR lesson IN SELECT * FROM jsonb_array_elements(block.data->'lessons') WITH ORDINALITY AS l(data, n)
        LOOP
            SELECT "Id" INTO lesson_id FROM "Lessons" WHERE "OrganizationId" IS NULL AND
                ("Id" = (lesson.data->>'id')::uuid OR ("TopicId" = topic_id AND "Title" = lesson.data->>'title'))
            ORDER BY ("Id" = (lesson.data->>'id')::uuid) DESC, "IsArchived", "Id" LIMIT 1;
            IF lesson_id IS NULL THEN
                lesson_id := (lesson.data->>'id')::uuid;
                INSERT INTO "Lessons" ("Id", "TopicId", "Slug", "Title", "OrderInTopic")
                VALUES (lesson_id, topic_id, 'lesson-' || replace(lesson_id::text, '-', ''), lesson.data->>'title', lesson.n);
            END IF;
            UPDATE "Lessons" SET "TopicId" = topic_id, "Title" = lesson.data->>'title',
                "OrderInTopic" = lesson.n, "CoursePosition" = (block.n - 1) * 5 + lesson.n, "IsArchived" = false
            WHERE "Id" = lesson_id;

        END LOOP;
    END LOOP;

    UPDATE "Lessons" SET "IsArchived" = true WHERE "OrganizationId" IS NULL AND "CoursePosition" IS NULL;
    UPDATE "Topics" t SET "IsArchived" = true WHERE t."OrganizationId" IS NULL
        AND NOT EXISTS (SELECT 1 FROM "Lessons" l WHERE l."TopicId" = t."Id" AND l."CoursePosition" IS NOT NULL);
    UPDATE "Skills" SET "IsArchived" = true WHERE "OrganizationId" IS NULL AND "Id" <> course_id;

    -- On a fresh installation the guidebook migration ran before the lessons existed.
    UPDATE "Techniques" article SET "PrimarySkillId" = course_id,
        "Body" = CASE WHEN right(article."Body", length('Урок «' || l."Title" || '»')) = 'Урок «' || l."Title" || '»'
            THEN left(article."Body", -length('Урок «' || l."Title" || '»'))
                || '[Урок «' || l."Title" || '»](/session/' || l."Id" || ')'
            ELSE article."Body" END
    FROM "Lessons" l WHERE l."CoursePosition" = article."SortOrder" AND article."OrganizationId" IS NULL
        AND article."Id" = md5('phone-course/' || article."Slug")::uuid;
END $publish$;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261205160152_PublishSellevateCourse', '9.0.4');

CREATE UNIQUE INDEX IF NOT EXISTS "IX_UserTechniqueProgress_OrganizationId_UserId_TechniqueId"
    ON "UserTechniqueProgress" ("OrganizationId", "UserId", "TechniqueId");
CREATE INDEX IF NOT EXISTS "IX_UserTechniqueProgress_OrganizationId_UserId"
    ON "UserTechniqueProgress" ("OrganizationId", "UserId");
DROP INDEX IF EXISTS "IX_UserTechniqueProgress_UserId_TechniqueId";
DROP INDEX IF EXISTS "IX_UserTechniqueProgress_UserId";

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261205163000_ScopeTechniqueProgressIndexes', '9.0.4');

ALTER TABLE "DialogReviewNotes"
    DROP CONSTRAINT "CK_DialogReviewNotes_CoachingNoteQuote",
    ADD CONSTRAINT "CK_DialogReviewNotes_CoachingNoteQuote" CHECK (
        "Kind" <> 'coaching_note'
        OR ("QuotedText" IS NOT NULL AND length(btrim("QuotedText")) > 0)
        OR ("QuotedText" IS NULL AND "QuotedFromMessageIndex" IS NULL AND "QuotedToMessageIndex" IS NULL)
    );

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261211184000_AllowGeneralDialogCoachingNotes', '9.0.4');

ALTER TABLE "DialogReviewNotes" ADD "MessageComments" jsonb;

ALTER TABLE "DialogReviewNotes"
    DROP CONSTRAINT "CK_DialogReviewNotes_Comment",
    ADD CONSTRAINT "CK_DialogReviewNotes_Comment"
    CHECK (length(btrim("Comment")) > 0 OR
        ("Kind" = 'coaching_note' AND COALESCE(jsonb_array_length("MessageComments"), 0) > 0));

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261211185506_AddDialogMessageComments', '9.0.4');

COMMIT;
