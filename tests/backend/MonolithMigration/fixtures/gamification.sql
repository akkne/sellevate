CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

START TRANSACTION;
CREATE TABLE "Achievements" (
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

CREATE TABLE "ExerciseTypeRewards" (
    "Id" uuid NOT NULL,
    "ExerciseType" character varying(40) NOT NULL,
    "BaseXpReward" integer NOT NULL,
    CONSTRAINT "PK_ExerciseTypeRewards" PRIMARY KEY ("Id")
);

CREATE TABLE "GamificationSettings" (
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

CREATE TABLE "LeagueMemberships" (
    "Id" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "LeagueId" uuid NOT NULL,
    "WeeklyXpAmount" integer NOT NULL,
    "Rank" integer NOT NULL,
    "PromotionOutcome" text,
    CONSTRAINT "PK_LeagueMemberships" PRIMARY KEY ("Id")
);

CREATE TABLE "Leagues" (
    "Id" uuid NOT NULL,
    "Tier" text NOT NULL,
    "WeekStartDate" date NOT NULL,
    "WeekEndDate" date NOT NULL,
    CONSTRAINT "PK_Leagues" PRIMARY KEY ("Id")
);

CREATE TABLE "LeagueSettings" (
    "Id" uuid NOT NULL,
    "MaximumLeagueParticipantCount" integer NOT NULL,
    "PromotionZoneSize" integer NOT NULL,
    "DemotionZoneSize" integer NOT NULL,
    "CurrentPeriodStartDate" date,
    "CurrentPeriodEndsAt" timestamp with time zone,
    "PeriodLengthDays" integer NOT NULL,
    CONSTRAINT "PK_LeagueSettings" PRIMARY KEY ("Id")
);

CREATE TABLE "LeagueTiers" (
    "Id" uuid NOT NULL,
    "Key" character varying(40) NOT NULL,
    "Name" character varying(60) NOT NULL,
    "Color" character varying(20) NOT NULL,
    "Order" integer NOT NULL,
    CONSTRAINT "PK_LeagueTiers" PRIMARY KEY ("Id")
);

CREATE TABLE "StreakMilestones" (
    "Id" uuid NOT NULL,
    "DayCount" integer NOT NULL,
    "XpReward" integer NOT NULL,
    CONSTRAINT "PK_StreakMilestones" PRIMARY KEY ("Id")
);

CREATE TABLE "UserAchievements" (
    "Id" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "AchievementId" uuid NOT NULL,
    "UnlockedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_UserAchievements" PRIMARY KEY ("Id")
);

CREATE TABLE "UserLearningProgress" (
    "UserId" uuid NOT NULL,
    "CompletedLessonCount" integer NOT NULL,
    "HasCompletedAnySkill" boolean NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_UserLearningProgress" PRIMARY KEY ("UserId")
);

CREATE TABLE "UserReplicas" (
    "UserId" uuid NOT NULL,
    "Email" character varying(320) NOT NULL,
    "DisplayName" character varying(200) NOT NULL,
    "AvatarKey" text,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_UserReplicas" PRIMARY KEY ("UserId")
);

CREATE TABLE "UserStreaks" (
    "Id" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "CurrentStreakDayCount" integer NOT NULL,
    "LongestStreakDayCount" integer NOT NULL,
    "LastActivityDate" date,
    CONSTRAINT "PK_UserStreaks" PRIMARY KEY ("Id")
);

CREATE TABLE "UserXpRecords" (
    "Id" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "Amount" integer NOT NULL,
    "Source" text NOT NULL,
    "EarnedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_UserXpRecords" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX "IX_Achievements_Key" ON "Achievements" ("Key");

CREATE UNIQUE INDEX "IX_ExerciseTypeRewards_ExerciseType" ON "ExerciseTypeRewards" ("ExerciseType");

CREATE INDEX "IX_LeagueMemberships_LeagueId" ON "LeagueMemberships" ("LeagueId");

CREATE UNIQUE INDEX "IX_LeagueMemberships_UserId_LeagueId" ON "LeagueMemberships" ("UserId", "LeagueId");

CREATE INDEX "IX_Leagues_WeekStartDate_Tier" ON "Leagues" ("WeekStartDate", "Tier");

CREATE UNIQUE INDEX "IX_LeagueTiers_Key" ON "LeagueTiers" ("Key");

CREATE UNIQUE INDEX "IX_StreakMilestones_DayCount" ON "StreakMilestones" ("DayCount");

CREATE UNIQUE INDEX "IX_UserAchievements_UserId_AchievementId" ON "UserAchievements" ("UserId", "AchievementId");

CREATE INDEX "IX_UserStreaks_UserId" ON "UserStreaks" ("UserId");

CREATE INDEX "IX_UserXpRecords_UserId" ON "UserXpRecords" ("UserId");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260620223357_InitialGamificationSchema', '9.0.4');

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
VALUES ('20260621005204_AddOutboxMessages', '9.0.4');

DROP INDEX "IX_UserStreaks_UserId";

ALTER TABLE "UserXpRecords" ADD "SourceEventId" uuid;

CREATE UNIQUE INDEX "IX_UserXpRecords_SourceEventId" ON "UserXpRecords" ("SourceEventId") WHERE "SourceEventId" IS NOT NULL;

CREATE UNIQUE INDEX "IX_UserStreaks_UserId" ON "UserStreaks" ("UserId");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260621091041_AddXpRecordSourceEventIdIdempotency', '9.0.4');

DROP INDEX "IX_Leagues_WeekStartDate_Tier";

CREATE UNIQUE INDEX "IX_Leagues_WeekStartDate_Tier" ON "Leagues" ("WeekStartDate", "Tier");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260621120000_AddLeagueUniqueConstraints', '9.0.4');

ALTER TABLE "OutboxMessages" ADD "OrganizationId" uuid;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260814200714_AddOutboxMessageOrganizationId', '9.0.4');

ALTER TABLE "UserXpRecords" ADD "OrganizationId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';

ALTER TABLE "UserStreaks" ADD "OrganizationId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';

ALTER TABLE "UserLearningProgress" ADD "OrganizationId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';

ALTER TABLE "UserAchievements" ADD "OrganizationId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';

ALTER TABLE "LeagueSettings" ADD "OrganizationId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';

ALTER TABLE "Leagues" ADD "OrganizationId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';

ALTER TABLE "LeagueMemberships" ADD "OrganizationId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';

ALTER TABLE "UserLearningProgress" DROP CONSTRAINT "PK_UserLearningProgress";

ALTER TABLE "UserLearningProgress" ADD CONSTRAINT "PK_UserLearningProgress" PRIMARY KEY ("OrganizationId", "UserId");

DROP INDEX "IX_UserStreaks_UserId";

CREATE UNIQUE INDEX "IX_UserStreaks_OrganizationId_UserId" ON "UserStreaks" ("OrganizationId", "UserId");

DROP INDEX "IX_UserAchievements_UserId_AchievementId";

CREATE UNIQUE INDEX "IX_UserAchievements_OrganizationId_UserId_AchievementId" ON "UserAchievements" ("OrganizationId", "UserId", "AchievementId");

DROP INDEX "IX_Leagues_WeekStartDate_Tier";

CREATE UNIQUE INDEX "IX_Leagues_OrganizationId_WeekStartDate_Tier" ON "Leagues" ("OrganizationId", "WeekStartDate", "Tier");

CREATE UNIQUE INDEX "IX_LeagueSettings_OrganizationId" ON "LeagueSettings" ("OrganizationId");

ALTER TABLE "UserXpRecords" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserXpRecords" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserXpRecords_tenant_isolation" ON "UserXpRecords";

CREATE POLICY "UserXpRecords_tenant_isolation" ON "UserXpRecords"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "UserStreaks" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserStreaks" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserStreaks_tenant_isolation" ON "UserStreaks";

CREATE POLICY "UserStreaks_tenant_isolation" ON "UserStreaks"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "UserLearningProgress" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserLearningProgress" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserLearningProgress_tenant_isolation" ON "UserLearningProgress";

CREATE POLICY "UserLearningProgress_tenant_isolation" ON "UserLearningProgress"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "UserAchievements" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserAchievements" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserAchievements_tenant_isolation" ON "UserAchievements";

CREATE POLICY "UserAchievements_tenant_isolation" ON "UserAchievements"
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

ALTER TABLE "LeagueMemberships" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "LeagueMemberships" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "LeagueMemberships_tenant_isolation" ON "LeagueMemberships";

CREATE POLICY "LeagueMemberships_tenant_isolation" ON "LeagueMemberships"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260815213223_AddOrganizationId', '9.0.4');

ALTER TABLE "UserXpRecords" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserXpRecords" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserXpRecords_tenant_isolation" ON "UserXpRecords";

CREATE POLICY "UserXpRecords_tenant_isolation" ON "UserXpRecords"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "UserStreaks" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserStreaks" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserStreaks_tenant_isolation" ON "UserStreaks";

CREATE POLICY "UserStreaks_tenant_isolation" ON "UserStreaks"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "UserLearningProgress" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserLearningProgress" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserLearningProgress_tenant_isolation" ON "UserLearningProgress";

CREATE POLICY "UserLearningProgress_tenant_isolation" ON "UserLearningProgress"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "UserAchievements" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserAchievements" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserAchievements_tenant_isolation" ON "UserAchievements";

CREATE POLICY "UserAchievements_tenant_isolation" ON "UserAchievements"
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

ALTER TABLE "LeagueMemberships" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "LeagueMemberships" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "LeagueMemberships_tenant_isolation" ON "LeagueMemberships";

CREATE POLICY "LeagueMemberships_tenant_isolation" ON "LeagueMemberships"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20260816113612_RefreshTenantPoliciesForPlatformStaff', '9.0.4');

COMMIT;
