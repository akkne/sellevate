-- Sellevate.Api / gamification. Снимок для сверки, без записи в базу.
-- При установке используйте Sellevate.Api --migrate-only и инструкцию переноса.
BEGIN;
SET LOCAL search_path = "gamification";
DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'gamification') THEN
        CREATE SCHEMA gamification;
    END IF;
END $EF$;


CREATE TABLE gamification."Achievements" (
    "Id" uuid NOT NULL,
    "Key" text NOT NULL,
    "Title" text NOT NULL,
    "Description" text NOT NULL,
    "IconEmoji" text NOT NULL,
    "ConditionType" text NOT NULL,
    "ConditionThreshold" integer NOT NULL,
    "SortOrder" integer NOT NULL,
    CONSTRAINT "PK_Achievements" PRIMARY KEY ("Id")
);


CREATE TABLE gamification."CompletedActivities" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "Kind" character varying(32) NOT NULL,
    "SubjectId" character varying(128) NOT NULL,
    "CompletedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_CompletedActivities" PRIMARY KEY ("Id")
);


CREATE TABLE gamification."ExerciseTypeRewards" (
    "Id" uuid NOT NULL,
    "ExerciseType" character varying(40) NOT NULL,
    "BaseXpReward" integer NOT NULL,
    CONSTRAINT "PK_ExerciseTypeRewards" PRIMARY KEY ("Id")
);


CREATE TABLE gamification."GamificationSettings" (
    "Id" uuid NOT NULL,
    "DailyXpGoal" integer NOT NULL,
    "WeeklyXpGoal" integer NOT NULL,
    "DialogXpMultiplier" double precision NOT NULL,
    "DialogWeightConfidence" integer NOT NULL,
    "DialogWeightStructure" integer NOT NULL,
    "DialogWeightObjection" integer NOT NULL,
    "DialogWeightGoal" integer NOT NULL,
    CONSTRAINT "PK_GamificationSettings" PRIMARY KEY ("Id")
);


CREATE TABLE gamification."LeagueMemberships" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "LeagueId" uuid NOT NULL,
    "WeeklyXpAmount" integer NOT NULL,
    "Rank" integer NOT NULL,
    "PromotionOutcome" text,
    CONSTRAINT "PK_LeagueMemberships" PRIMARY KEY ("Id")
);


CREATE TABLE gamification."Leagues" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "Tier" text NOT NULL,
    "WeekStartDate" date NOT NULL,
    "WeekEndDate" date NOT NULL,
    CONSTRAINT "PK_Leagues" PRIMARY KEY ("Id")
);


CREATE TABLE gamification."LeagueSettings" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "MaximumLeagueParticipantCount" integer NOT NULL,
    "PromotionZoneSize" integer NOT NULL,
    "DemotionZoneSize" integer NOT NULL,
    "CurrentPeriodStartDate" date,
    "CurrentPeriodEndsAt" timestamp with time zone,
    "PeriodLengthDays" integer NOT NULL,
    CONSTRAINT "PK_LeagueSettings" PRIMARY KEY ("Id")
);


CREATE TABLE gamification."LeagueTiers" (
    "Id" uuid NOT NULL,
    "Key" character varying(40) NOT NULL,
    "Name" character varying(60) NOT NULL,
    "Color" character varying(20) NOT NULL,
    "Order" integer NOT NULL,
    CONSTRAINT "PK_LeagueTiers" PRIMARY KEY ("Id")
);


CREATE TABLE gamification."StreakMilestones" (
    "Id" uuid NOT NULL,
    "DayCount" integer NOT NULL,
    "XpReward" integer NOT NULL,
    CONSTRAINT "PK_StreakMilestones" PRIMARY KEY ("Id")
);


CREATE TABLE gamification."UserLearningProgress" (
    "UserId" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "CompletedLessonCount" integer NOT NULL,
    "HasCompletedAnySkill" boolean NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_UserLearningProgress" PRIMARY KEY ("OrganizationId", "UserId")
);


CREATE TABLE gamification."UserReplicas" (
    "UserId" uuid NOT NULL,
    "Email" character varying(320) NOT NULL,
    "DisplayName" character varying(200) NOT NULL,
    "AvatarKey" text,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_UserReplicas" PRIMARY KEY ("UserId")
);


CREATE TABLE gamification."UserStreaks" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "CurrentStreakDayCount" integer NOT NULL,
    "LongestStreakDayCount" integer NOT NULL,
    "LastActivityDate" date,
    CONSTRAINT "PK_UserStreaks" PRIMARY KEY ("Id")
);


CREATE TABLE gamification."UserAchievements" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "AchievementId" uuid NOT NULL,
    "UnlockedAt" timestamp with time zone NOT NULL,
    "ActivityId" uuid,
    CONSTRAINT "PK_UserAchievements" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_UserAchievements_CompletedActivities_ActivityId" FOREIGN KEY ("ActivityId") REFERENCES gamification."CompletedActivities" ("Id") ON DELETE RESTRICT
);


CREATE TABLE gamification."UserXpRecords" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "Amount" integer NOT NULL,
    "Source" text NOT NULL,
    "EarnedAt" timestamp with time zone NOT NULL,
    "SourceEventId" uuid,
    "ActivityId" uuid,
    "StreakDayCount" integer,
    "StreakDate" date,
    CONSTRAINT "PK_UserXpRecords" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_UserXpRecords_CompletedActivities_ActivityId" FOREIGN KEY ("ActivityId") REFERENCES gamification."CompletedActivities" ("Id") ON DELETE RESTRICT
);


CREATE UNIQUE INDEX "IX_Achievements_Key" ON gamification."Achievements" ("Key");


CREATE INDEX "IX_CompletedActivities_CompletedAt_Id" ON gamification."CompletedActivities" ("CompletedAt", "Id");


CREATE UNIQUE INDEX "IX_CompletedActivities_OrganizationId_UserId_Kind_SubjectId" ON gamification."CompletedActivities" ("OrganizationId", "UserId", "Kind", "SubjectId");


CREATE UNIQUE INDEX "IX_ExerciseTypeRewards_ExerciseType" ON gamification."ExerciseTypeRewards" ("ExerciseType");


CREATE INDEX "IX_LeagueMemberships_OrganizationId_LeagueId" ON gamification."LeagueMemberships" ("OrganizationId", "LeagueId");


CREATE UNIQUE INDEX "IX_LeagueMemberships_OrganizationId_UserId_LeagueId" ON gamification."LeagueMemberships" ("OrganizationId", "UserId", "LeagueId");


CREATE UNIQUE INDEX "IX_Leagues_OrganizationId_WeekStartDate_Tier" ON gamification."Leagues" ("OrganizationId", "WeekStartDate", "Tier");


CREATE UNIQUE INDEX "IX_LeagueSettings_OrganizationId" ON gamification."LeagueSettings" ("OrganizationId");


CREATE UNIQUE INDEX "IX_LeagueTiers_Key" ON gamification."LeagueTiers" ("Key");


CREATE UNIQUE INDEX "IX_StreakMilestones_DayCount" ON gamification."StreakMilestones" ("DayCount");


CREATE INDEX "IX_UserAchievements_ActivityId" ON gamification."UserAchievements" ("ActivityId") WHERE "ActivityId" IS NOT NULL;


CREATE UNIQUE INDEX "IX_UserAchievements_OrganizationId_UserId_AchievementId" ON gamification."UserAchievements" ("OrganizationId", "UserId", "AchievementId");


CREATE UNIQUE INDEX "IX_UserStreaks_OrganizationId_UserId" ON gamification."UserStreaks" ("OrganizationId", "UserId");


CREATE INDEX "IX_UserXpRecords_ActivityId" ON gamification."UserXpRecords" ("ActivityId") WHERE "ActivityId" IS NOT NULL;


CREATE INDEX "IX_UserXpRecords_OrganizationId_UserId" ON gamification."UserXpRecords" ("OrganizationId", "UserId");


CREATE UNIQUE INDEX "IX_UserXpRecords_SourceEventId" ON gamification."UserXpRecords" ("SourceEventId") WHERE "SourceEventId" IS NOT NULL;

-- История EF в этой схеме
DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'gamification') THEN
        CREATE SCHEMA gamification;
    END IF;
END $EF$;
CREATE TABLE gamification."__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);
-- 20260620223357_InitialGamificationSchema
-- 20260621005204_AddOutboxMessages
-- 20260621091041_AddXpRecordSourceEventIdIdempotency
-- 20260621120000_AddLeagueUniqueConstraints
-- 20260814200714_AddOutboxMessageOrganizationId
-- 20260815213223_AddOrganizationId
-- 20260816113612_RefreshTenantPoliciesForPlatformStaff
-- 20270101131720_ModuleSchema
-- 20270101132240_LinkActivityRewards

ALTER TABLE "gamification"."CompletedActivities" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "gamification"."CompletedActivities" FORCE ROW LEVEL SECURITY;
CREATE POLICY "CompletedActivities_tenant_isolation" ON "gamification"."CompletedActivities"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on'
        OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "LeagueMemberships" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "LeagueMemberships" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "LeagueMemberships_tenant_isolation" ON "LeagueMemberships";

CREATE POLICY "LeagueMemberships_tenant_isolation" ON "LeagueMemberships"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "LeagueSettings" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "LeagueSettings" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "LeagueSettings_tenant_isolation" ON "LeagueSettings";

CREATE POLICY "LeagueSettings_tenant_isolation" ON "LeagueSettings"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "Leagues" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Leagues" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Leagues_tenant_isolation" ON "Leagues";

CREATE POLICY "Leagues_tenant_isolation" ON "Leagues"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "UserAchievements" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserAchievements" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserAchievements_tenant_isolation" ON "UserAchievements";

CREATE POLICY "UserAchievements_tenant_isolation" ON "UserAchievements"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "UserLearningProgress" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserLearningProgress" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserLearningProgress_tenant_isolation" ON "UserLearningProgress";

CREATE POLICY "UserLearningProgress_tenant_isolation" ON "UserLearningProgress"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "UserStreaks" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserStreaks" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserStreaks_tenant_isolation" ON "UserStreaks";

CREATE POLICY "UserStreaks_tenant_isolation" ON "UserStreaks"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "UserXpRecords" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserXpRecords" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserXpRecords_tenant_isolation" ON "UserXpRecords";

CREATE POLICY "UserXpRecords_tenant_isolation" ON "UserXpRecords"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);
ROLLBACK;
