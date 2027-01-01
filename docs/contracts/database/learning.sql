-- Sellevate.Api / learning. Снимок для сверки, без записи в базу.
-- При установке используйте Sellevate.Api --migrate-only и инструкцию переноса.
BEGIN;
SET LOCAL search_path = "learning";
DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'learning') THEN
        CREATE SCHEMA learning;
    END IF;
END $EF$;


CREATE TABLE learning."Assignments" (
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
    "RepeatOfAssignmentId" uuid,
    "RepeatWaveIndex" integer,
    "Status" character varying(16) NOT NULL DEFAULT 'draft',
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    "ActivatedAt" timestamp with time zone,
    "ClosedAt" timestamp with time zone,
    "DeadlineNoticeSentAt" timestamp with time zone,
    CONSTRAINT "PK_Assignments" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Assignments_Assignments_RepeatOfAssignmentId" FOREIGN KEY ("RepeatOfAssignmentId") REFERENCES learning."Assignments" ("Id") ON DELETE RESTRICT
);


CREATE TABLE learning."ContentAdaptationJobs" (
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


CREATE TABLE learning."ContentGenerationJobs" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "CreatedBy" uuid,
    "Title" character varying(200) NOT NULL,
    "SourceMaterial" text NOT NULL,
    "GapSourceRef" character varying(200),
    "Status" character varying(20) NOT NULL DEFAULT 'structuring',
    "Structure" jsonb,
    "StructuredAt" timestamp with time zone,
    "StructuredMaterialLength" integer NOT NULL,
    "Insufficiency" jsonb,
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


CREATE TABLE learning."CourseIntroductions" (
    "OrganizationId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    CONSTRAINT "PK_CourseIntroductions" PRIMARY KEY ("OrganizationId", "UserId")
);


CREATE TABLE learning."DailyQuotes" (
    "Id" uuid NOT NULL,
    "Date" date NOT NULL,
    "Text" text NOT NULL,
    "Author" character varying(120) NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_DailyQuotes" PRIMARY KEY ("Id")
);


CREATE TABLE learning."DialogReviewNotes" (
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
    "MessageComments" jsonb,
    CONSTRAINT "PK_DialogReviewNotes" PRIMARY KEY ("Id")
);


CREATE TABLE learning."ExerciseTypePrompts" (
    "Id" uuid NOT NULL,
    "ExerciseType" text NOT NULL,
    "SystemPrompt" text NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_ExerciseTypePrompts" PRIMARY KEY ("Id")
);


CREATE TABLE learning."OrganizationProfileReplicas" (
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


CREATE TABLE learning."ProgramVersions" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "VersionNumber" integer NOT NULL,
    "Status" character varying(16) NOT NULL DEFAULT 'draft',
    "CreatedBy" uuid,
    "CreatedAt" timestamp with time zone NOT NULL,
    "PublishedAt" timestamp with time zone,
    CONSTRAINT "PK_ProgramVersions" PRIMARY KEY ("Id")
);


CREATE TABLE learning."ReferenceMaterials" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid,
    "ParentMaterialId" uuid,
    "BaseContentHash" character varying(64),
    "IsArchived" boolean NOT NULL DEFAULT FALSE,
    "SkillId" uuid NOT NULL,
    "Title" text NOT NULL,
    "MarkdownContent" text NOT NULL,
    "SortOrder" integer NOT NULL,
    "Category" text,
    "Tags" text,
    CONSTRAINT "PK_ReferenceMaterials" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_ReferenceMaterials_ReferenceMaterials_ParentMaterialId" FOREIGN KEY ("ParentMaterialId") REFERENCES learning."ReferenceMaterials" ("Id") ON DELETE RESTRICT
);


CREATE TABLE learning."Skills" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid,
    "IsArchived" boolean NOT NULL DEFAULT FALSE,
    "IconicName" text NOT NULL,
    "OrderInTree" integer NOT NULL,
    "Title" text NOT NULL,
    "Description" text,
    "Stage" text NOT NULL DEFAULT 'general',
    CONSTRAINT "PK_Skills" PRIMARY KEY ("Id")
);


CREATE TABLE learning."SkillStages" (
    "Id" uuid NOT NULL,
    "Key" character varying(40) NOT NULL,
    "Label" character varying(60) NOT NULL,
    "Accent" character varying(40) NOT NULL,
    "Order" integer NOT NULL,
    CONSTRAINT "PK_SkillStages" PRIMARY KEY ("Id")
);


CREATE TABLE learning."TeamSkillGapDismissals" (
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


CREATE TABLE learning."Techniques" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid,
    "ParentTechniqueId" uuid,
    "BaseContentHash" character varying(64),
    "IsArchived" boolean NOT NULL DEFAULT FALSE,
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
    CONSTRAINT "PK_Techniques" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Techniques_Techniques_ParentTechniqueId" FOREIGN KEY ("ParentTechniqueId") REFERENCES learning."Techniques" ("Id") ON DELETE RESTRICT
);


CREATE TABLE learning."UserDialogScores" (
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


CREATE TABLE learning."UserExerciseAttempts" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "LessonVersionId" uuid,
    "ExerciseId" uuid NOT NULL,
    "SerializedAnswer" jsonb NOT NULL,
    "IsCorrect" boolean NOT NULL,
    "Score" integer NOT NULL,
    "SerializedAiFeedback" jsonb,
    "AttemptedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_UserExerciseAttempts" PRIMARY KEY ("Id")
);


CREATE TABLE learning."UserLessonProgressRecords" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "LessonId" uuid NOT NULL,
    "LessonVersionId" uuid,
    "Status" text NOT NULL,
    "BestScore" integer NOT NULL,
    "CompletedAt" timestamp with time zone,
    CONSTRAINT "PK_UserLessonProgressRecords" PRIMARY KEY ("Id")
);


CREATE TABLE learning."UserReplicas" (
    "UserId" uuid NOT NULL,
    "Email" character varying(320) NOT NULL,
    "DisplayName" character varying(200) NOT NULL,
    "AvatarKey" text,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_UserReplicas" PRIMARY KEY ("UserId")
);


CREATE TABLE learning."UserSkillProgressRecords" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "SkillId" uuid NOT NULL,
    "Status" text NOT NULL,
    "CompletedLessonCount" integer NOT NULL,
    "TotalLessonCount" integer NOT NULL,
    CONSTRAINT "PK_UserSkillProgressRecords" PRIMARY KEY ("Id")
);


CREATE TABLE learning."UserTechniqueProgress" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "TechniqueId" uuid NOT NULL,
    "Level" integer NOT NULL,
    "MasteryPercent" integer NOT NULL,
    "PracticeCount" integer NOT NULL,
    "LastPracticedAt" timestamp with time zone,
    "FirstSeenAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_UserTechniqueProgress" PRIMARY KEY ("Id")
);


CREATE TABLE learning."AssignmentProgressRecords" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "AssignmentId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "IssuedAt" timestamp with time zone,
    "Status" character varying(20) NOT NULL DEFAULT 'not_started',
    "BestScore" integer,
    "AttemptCount" integer NOT NULL,
    "FirstOpenedAt" timestamp with time zone,
    "CompletedAt" timestamp with time zone,
    CONSTRAINT "PK_AssignmentProgressRecords" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_AssignmentProgressRecords_Assignments_AssignmentId" FOREIGN KEY ("AssignmentId") REFERENCES learning."Assignments" ("Id") ON DELETE RESTRICT
);


CREATE TABLE learning."AssignmentReminderRequests" (
    "OrganizationId" uuid NOT NULL,
    "RequestId" uuid NOT NULL,
    "AssignmentId" uuid NOT NULL,
    "RequestedBy" uuid NOT NULL,
    "Scope" character varying(32) NOT NULL,
    "RecipientIds" uuid[] NOT NULL,
    "RequestedAt" timestamp with time zone NOT NULL,
    "ProcessedAt" timestamp with time zone,
    CONSTRAINT "PK_AssignmentReminderRequests" PRIMARY KEY ("OrganizationId", "RequestId"),
    CONSTRAINT "FK_AssignmentReminderRequests_Assignments_AssignmentId" FOREIGN KEY ("AssignmentId") REFERENCES learning."Assignments" ("Id") ON DELETE RESTRICT
);


CREATE TABLE learning."ContentAdaptationItems" (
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
    CONSTRAINT "FK_ContentAdaptationItems_ContentAdaptationJobs_JobId" FOREIGN KEY ("JobId") REFERENCES learning."ContentAdaptationJobs" ("Id") ON DELETE CASCADE
);


CREATE TABLE learning."ProgramEnrollments" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "ProgramVersionId" uuid NOT NULL,
    "PreviousProgramVersionId" uuid,
    "GuidebookProgramVersionIds" uuid[] NOT NULL DEFAULT ('{}'::uuid[]),
    "EnrolledAt" timestamp with time zone NOT NULL,
    "SwitchedAt" timestamp with time zone,
    CONSTRAINT "PK_ProgramEnrollments" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_ProgramEnrollments_ProgramVersions_ProgramVersionId" FOREIGN KEY ("ProgramVersionId") REFERENCES learning."ProgramVersions" ("Id") ON DELETE RESTRICT
);


CREATE TABLE learning."ProgramItems" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid NOT NULL,
    "ProgramVersionId" uuid NOT NULL,
    "SkillId" uuid NOT NULL,
    "LessonId" uuid NOT NULL,
    "LessonVersionId" uuid NOT NULL,
    "OrderIndex" integer NOT NULL,
    CONSTRAINT "PK_ProgramItems" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_ProgramItems_ProgramVersions_ProgramVersionId" FOREIGN KEY ("ProgramVersionId") REFERENCES learning."ProgramVersions" ("Id") ON DELETE CASCADE
);


CREATE TABLE learning."Topics" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid,
    "SkillId" uuid NOT NULL,
    "IsArchived" boolean NOT NULL DEFAULT FALSE,
    "IconicName" text NOT NULL,
    "OrderInSkill" integer NOT NULL,
    "Title" text NOT NULL,
    CONSTRAINT "PK_Topics" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Topics_Skills_SkillId" FOREIGN KEY ("SkillId") REFERENCES learning."Skills" ("Id") ON DELETE CASCADE
);


CREATE TABLE learning."TechniqueCoaches" (
    "Id" uuid NOT NULL,
    "TechniqueId" uuid NOT NULL,
    "AvatarSeed" character varying(64) NOT NULL,
    "Name" character varying(120) NOT NULL,
    "Role" character varying(120) NOT NULL,
    "Quote" text NOT NULL,
    "ChallengesJson" jsonb,
    CONSTRAINT "PK_TechniqueCoaches" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_TechniqueCoaches_Techniques_TechniqueId" FOREIGN KEY ("TechniqueId") REFERENCES learning."Techniques" ("Id") ON DELETE CASCADE
);


CREATE TABLE learning."TechniqueSkills" (
    "TechniqueId" uuid NOT NULL,
    "SkillId" uuid NOT NULL,
    CONSTRAINT "PK_TechniqueSkills" PRIMARY KEY ("TechniqueId", "SkillId"),
    CONSTRAINT "FK_TechniqueSkills_Techniques_TechniqueId" FOREIGN KEY ("TechniqueId") REFERENCES learning."Techniques" ("Id") ON DELETE CASCADE
);


CREATE TABLE learning."Lessons" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid,
    "ParentLessonId" uuid,
    "Slug" character varying(160) NOT NULL,
    "IsArchived" boolean NOT NULL DEFAULT FALSE,
    "CoursePosition" integer,
    "TopicId" uuid NOT NULL,
    "OrderInTopic" integer NOT NULL,
    "Title" text NOT NULL,
    CONSTRAINT "PK_Lessons" PRIMARY KEY ("Id"),
    CONSTRAINT "CK_Lessons_CoursePosition" CHECK ("CoursePosition" IS NULL OR ("OrganizationId" IS NULL AND "CoursePosition" BETWEEN 1 AND 20)),
    CONSTRAINT "FK_Lessons_Lessons_ParentLessonId" FOREIGN KEY ("ParentLessonId") REFERENCES learning."Lessons" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_Lessons_Topics_TopicId" FOREIGN KEY ("TopicId") REFERENCES learning."Topics" ("Id") ON DELETE CASCADE
);


CREATE TABLE learning."Exercises" (
    "Id" uuid NOT NULL,
    "OrganizationId" uuid,
    "LessonId" uuid NOT NULL,
    "Type" text NOT NULL,
    "OrderInLesson" integer NOT NULL,
    "SerializedContent" jsonb NOT NULL,
    "CustomAiPrompt" text,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_Exercises" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Exercises_Lessons_LessonId" FOREIGN KEY ("LessonId") REFERENCES learning."Lessons" ("Id") ON DELETE CASCADE
);


CREATE TABLE learning."LessonVersions" (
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
    CONSTRAINT "FK_LessonVersions_LessonVersions_BaseVersionId" FOREIGN KEY ("BaseVersionId") REFERENCES learning."LessonVersions" ("Id") ON DELETE SET NULL,
    CONSTRAINT "FK_LessonVersions_Lessons_LessonId" FOREIGN KEY ("LessonId") REFERENCES learning."Lessons" ("Id") ON DELETE CASCADE
);


CREATE INDEX "IX_AssignmentProgressRecords_AssignmentId_Status" ON learning."AssignmentProgressRecords" ("AssignmentId", "Status");


CREATE INDEX "IX_AssignmentProgressRecords_IssuedAt_OrganizationId" ON learning."AssignmentProgressRecords" ("IssuedAt", "OrganizationId") WHERE "IssuedAt" IS NOT NULL;


CREATE UNIQUE INDEX "IX_AssignmentProgressRecords_OrganizationId_AssignmentId_UserId" ON learning."AssignmentProgressRecords" ("OrganizationId", "AssignmentId", "UserId");


CREATE INDEX "IX_AssignmentProgressRecords_OrganizationId_UserId_Status" ON learning."AssignmentProgressRecords" ("OrganizationId", "UserId", "Status");


CREATE INDEX "IX_AssignmentReminderRequests_AssignmentId" ON learning."AssignmentReminderRequests" ("AssignmentId");


CREATE INDEX "IX_AssignmentReminderRequests_OrganizationId_RequestedAt" ON learning."AssignmentReminderRequests" ("OrganizationId", "RequestedAt") WHERE "ProcessedAt" IS NULL;


CREATE INDEX "IX_Assignments_OrganizationId_CreatedAt" ON learning."Assignments" ("OrganizationId", "CreatedAt");


CREATE INDEX "IX_Assignments_OrganizationId_Status_Deadline" ON learning."Assignments" ("OrganizationId", "Status", "Deadline");


CREATE UNIQUE INDEX "IX_Assignments_RepeatOfAssignmentId_RepeatWaveIndex" ON learning."Assignments" ("RepeatOfAssignmentId", "RepeatWaveIndex") WHERE "RepeatOfAssignmentId" IS NOT NULL;


CREATE INDEX "IX_ContentAdaptationItems_JobId" ON learning."ContentAdaptationItems" ("JobId");


CREATE INDEX "IX_ContentAdaptationItems_OrganizationId_ExerciseId_Status" ON learning."ContentAdaptationItems" ("OrganizationId", "ExerciseId", "Status");


CREATE INDEX "IX_ContentAdaptationItems_OrganizationId_JobId_LessonId_OrderI~" ON learning."ContentAdaptationItems" ("OrganizationId", "JobId", "LessonId", "OrderInLesson");


CREATE INDEX "IX_ContentAdaptationItems_OrganizationId_JobId_Status" ON learning."ContentAdaptationItems" ("OrganizationId", "JobId", "Status");


CREATE INDEX "IX_ContentAdaptationJobs_OrganizationId_CreatedAt" ON learning."ContentAdaptationJobs" ("OrganizationId", "CreatedAt");


CREATE INDEX "IX_ContentAdaptationJobs_OrganizationId_Status_CreatedAt" ON learning."ContentAdaptationJobs" ("OrganizationId", "Status", "CreatedAt");


CREATE UNIQUE INDEX "UX_ContentAdaptationJobs_Live" ON learning."ContentAdaptationJobs" ("OrganizationId", "Mode", "StageKey") WHERE "Status" IN ('preparing', 'awaiting_review');


CREATE INDEX "IX_ContentGenerationJobs_OrganizationId_CreatedAt" ON learning."ContentGenerationJobs" ("OrganizationId", "CreatedAt");


CREATE INDEX "IX_ContentGenerationJobs_OrganizationId_GapSourceRef" ON learning."ContentGenerationJobs" ("OrganizationId", "GapSourceRef") WHERE "GapSourceRef" IS NOT NULL;


CREATE INDEX "IX_ContentGenerationJobs_OrganizationId_ProducedLessonId" ON learning."ContentGenerationJobs" ("OrganizationId", "ProducedLessonId");


CREATE INDEX "IX_ContentGenerationJobs_OrganizationId_Status_CreatedAt" ON learning."ContentGenerationJobs" ("OrganizationId", "Status", "CreatedAt");


CREATE UNIQUE INDEX "IX_DailyQuotes_Date" ON learning."DailyQuotes" ("Date");


CREATE INDEX "IX_DialogReviewNotes_OrganizationId_Kind_Status_CreatedAt" ON learning."DialogReviewNotes" ("OrganizationId", "Kind", "Status", "CreatedAt");


CREATE INDEX "IX_DialogReviewNotes_OrganizationId_SessionId" ON learning."DialogReviewNotes" ("OrganizationId", "SessionId");


CREATE INDEX "IX_DialogReviewNotes_OrganizationId_SubjectUserId_Status" ON learning."DialogReviewNotes" ("OrganizationId", "SubjectUserId", "Status");


CREATE INDEX "IX_Exercises_LessonId" ON learning."Exercises" ("LessonId");


CREATE INDEX "IX_Exercises_OrganizationId_LessonId_OrderInLesson" ON learning."Exercises" ("OrganizationId", "LessonId", "OrderInLesson");


CREATE UNIQUE INDEX "IX_ExerciseTypePrompts_ExerciseType" ON learning."ExerciseTypePrompts" ("ExerciseType");


CREATE UNIQUE INDEX "IX_Lessons_CoursePosition" ON learning."Lessons" ("CoursePosition") WHERE "CoursePosition" IS NOT NULL;


CREATE UNIQUE INDEX "IX_Lessons_OrganizationId_Slug" ON learning."Lessons" ("OrganizationId", "Slug");


CREATE INDEX "IX_Lessons_OrganizationId_TopicId_OrderInTopic" ON learning."Lessons" ("OrganizationId", "TopicId", "OrderInTopic");


CREATE INDEX "IX_Lessons_ParentLessonId" ON learning."Lessons" ("ParentLessonId");


CREATE UNIQUE INDEX "IX_Lessons_Slug_Global" ON learning."Lessons" ("Slug") WHERE "OrganizationId" IS NULL;


CREATE INDEX "IX_Lessons_TopicId" ON learning."Lessons" ("TopicId");


CREATE INDEX "IX_LessonVersions_BaseVersionId" ON learning."LessonVersions" ("BaseVersionId");


CREATE UNIQUE INDEX "IX_LessonVersions_LessonId_Draft" ON learning."LessonVersions" ("LessonId") WHERE "Status" = 'draft';


CREATE UNIQUE INDEX "IX_LessonVersions_LessonId_VersionNumber" ON learning."LessonVersions" ("LessonId", "VersionNumber");


CREATE INDEX "IX_LessonVersions_OrganizationId_LessonId_VersionNumber" ON learning."LessonVersions" ("OrganizationId", "LessonId", "VersionNumber");


CREATE UNIQUE INDEX "IX_ProgramEnrollments_OrganizationId_UserId" ON learning."ProgramEnrollments" ("OrganizationId", "UserId");


CREATE INDEX "IX_ProgramEnrollments_ProgramVersionId" ON learning."ProgramEnrollments" ("ProgramVersionId");


CREATE INDEX "IX_ProgramItems_LessonVersionId" ON learning."ProgramItems" ("LessonVersionId");


CREATE INDEX "IX_ProgramItems_OrganizationId_ProgramVersionId_OrderIndex" ON learning."ProgramItems" ("OrganizationId", "ProgramVersionId", "OrderIndex");


CREATE UNIQUE INDEX "IX_ProgramItems_ProgramVersionId_LessonId" ON learning."ProgramItems" ("ProgramVersionId", "LessonId");


CREATE UNIQUE INDEX "IX_ProgramVersions_OrganizationId_Draft" ON learning."ProgramVersions" ("OrganizationId") WHERE "Status" = 'draft';


CREATE UNIQUE INDEX "IX_ProgramVersions_OrganizationId_VersionNumber" ON learning."ProgramVersions" ("OrganizationId", "VersionNumber");


CREATE INDEX "IX_ReferenceMaterials_OrganizationId_SkillId_SortOrder" ON learning."ReferenceMaterials" ("OrganizationId", "SkillId", "SortOrder");


CREATE INDEX "IX_ReferenceMaterials_ParentMaterialId" ON learning."ReferenceMaterials" ("ParentMaterialId");


CREATE UNIQUE INDEX "IX_Skills_IconicName_Global" ON learning."Skills" ("IconicName") WHERE "OrganizationId" IS NULL;


CREATE UNIQUE INDEX "IX_Skills_OrganizationId_IconicName" ON learning."Skills" ("OrganizationId", "IconicName");


CREATE INDEX "IX_Skills_OrganizationId_Stage" ON learning."Skills" ("OrganizationId", "Stage");


CREATE UNIQUE INDEX "IX_SkillStages_Key" ON learning."SkillStages" ("Key");


CREATE UNIQUE INDEX "IX_TeamSkillGapDismissals_OrganizationId_StageKey" ON learning."TeamSkillGapDismissals" ("OrganizationId", "StageKey");


CREATE UNIQUE INDEX "IX_TechniqueCoaches_TechniqueId" ON learning."TechniqueCoaches" ("TechniqueId");


CREATE INDEX "IX_Techniques_OrganizationId_PrimarySkillId" ON learning."Techniques" ("OrganizationId", "PrimarySkillId");


CREATE UNIQUE INDEX "IX_Techniques_OrganizationId_Slug" ON learning."Techniques" ("OrganizationId", "Slug");


CREATE INDEX "IX_Techniques_OrganizationId_SortOrder" ON learning."Techniques" ("OrganizationId", "SortOrder");


CREATE INDEX "IX_Techniques_ParentTechniqueId" ON learning."Techniques" ("ParentTechniqueId");


CREATE UNIQUE INDEX "IX_Techniques_Slug_Global" ON learning."Techniques" ("Slug") WHERE "OrganizationId" IS NULL;


CREATE INDEX "IX_TechniqueSkills_SkillId" ON learning."TechniqueSkills" ("SkillId");


CREATE UNIQUE INDEX "IX_Topics_IconicName_Global" ON learning."Topics" ("IconicName") WHERE "OrganizationId" IS NULL;


CREATE UNIQUE INDEX "IX_Topics_OrganizationId_IconicName" ON learning."Topics" ("OrganizationId", "IconicName");


CREATE INDEX "IX_Topics_OrganizationId_SkillId_OrderInSkill" ON learning."Topics" ("OrganizationId", "SkillId", "OrderInSkill");


CREATE INDEX "IX_Topics_SkillId" ON learning."Topics" ("SkillId");


CREATE INDEX "IX_UserDialogScores_OrganizationId_UserId_DialogModeKey_Evalua~" ON learning."UserDialogScores" ("OrganizationId", "UserId", "DialogModeKey", "EvaluatedAt");


CREATE UNIQUE INDEX "IX_UserDialogScores_OrganizationId_UserId_SessionId" ON learning."UserDialogScores" ("OrganizationId", "UserId", "SessionId");


CREATE INDEX "IX_UserExerciseAttempts_OrganizationId_LessonVersionId_Exercis~" ON learning."UserExerciseAttempts" ("OrganizationId", "LessonVersionId", "ExerciseId");


CREATE INDEX "IX_UserExerciseAttempts_OrganizationId_UserId_ExerciseId" ON learning."UserExerciseAttempts" ("OrganizationId", "UserId", "ExerciseId");


CREATE INDEX "IX_UserLessonProgressRecords_OrganizationId_LessonVersionId" ON learning."UserLessonProgressRecords" ("OrganizationId", "LessonVersionId");


CREATE INDEX "IX_UserLessonProgressRecords_OrganizationId_UserId_LessonId" ON learning."UserLessonProgressRecords" ("OrganizationId", "UserId", "LessonId");


CREATE INDEX "IX_UserSkillProgressRecords_OrganizationId_UserId_SkillId" ON learning."UserSkillProgressRecords" ("OrganizationId", "UserId", "SkillId");


CREATE INDEX "IX_UserTechniqueProgress_OrganizationId_UserId" ON learning."UserTechniqueProgress" ("OrganizationId", "UserId");


CREATE UNIQUE INDEX "IX_UserTechniqueProgress_OrganizationId_UserId_TechniqueId" ON learning."UserTechniqueProgress" ("OrganizationId", "UserId", "TechniqueId");

-- История EF в этой схеме
DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'learning') THEN
        CREATE SCHEMA learning;
    END IF;
END $EF$;
CREATE TABLE learning."__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);
-- 20260620233041_InitialLearningSchema
-- 20260621103815_AddOutboxMessages
-- 20260814200720_AddOutboxMessageOrganizationId
-- 20260815152225_AddOrganizationId
-- 20260816113551_RefreshTenantPoliciesForPlatformStaff
-- 20260817193243_AddLessonVersioning
-- 20260817195247_AddProgressLessonVersionBinding
-- 20260817203021_AddProgramVersioning
-- 20260817211121_AddContentOverrides
-- 20260817215519_AddOrganizationProfileReplica
-- 20260817223606_AddAssignments
-- 20260817225702_AddAssignmentThresholdEvaluation
-- 20260817234012_AddAssignmentDeadlineNotice
-- 20260818001925_AddAssignmentRepeats
-- 20260818005249_AddDialogReviewNotes
-- 20260818020720_AddContentGenerationJobs
-- 20260818023317_AddContentGenerationSufficiency
-- 20260818032546_AddTeamSkillGaps
-- 20260818040212_AddContentAdaptationBatches
-- 20261202090000_AddPhoneCourseTechniques
-- 20261202154743_KeepReceivedProgramVersions
-- 20261205160152_PublishSellevateCourse
-- 20261205163000_ScopeTechniqueProgressIndexes
-- 20261211184000_AllowGeneralDialogCoachingNotes
-- 20261211185506_AddDialogMessageComments
-- 20270101131615_ModuleSchema
-- 20270101132418_RecordAssignmentIssueTime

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

ALTER FUNCTION learning.program_item_reject_frozen_change()
    SET search_path = pg_catalog, learning, pg_temp;

CREATE TABLE learning."__MonolithActivation" (
    "Id" integer PRIMARY KEY CHECK ("Id" = 1),
    "SinceUtc" timestamp with time zone NOT NULL,
    "SeedState" text NOT NULL DEFAULT 'imported' CHECK ("SeedState" IN ('imported', 'pending', 'complete'))
);

ALTER TABLE "AssignmentProgressRecords" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "AssignmentProgressRecords" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "AssignmentProgressRecords_tenant_isolation" ON "AssignmentProgressRecords";

CREATE POLICY "AssignmentProgressRecords_tenant_isolation" ON "AssignmentProgressRecords"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "learning"."AssignmentReminderRequests" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "learning"."AssignmentReminderRequests" FORCE ROW LEVEL SECURITY;
CREATE POLICY "AssignmentReminderRequests_tenant_isolation" ON "learning"."AssignmentReminderRequests"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on'
        OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "Assignments" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Assignments" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Assignments_tenant_isolation" ON "Assignments";

CREATE POLICY "Assignments_tenant_isolation" ON "Assignments"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "ContentAdaptationItems" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "ContentAdaptationItems" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "ContentAdaptationItems_tenant_isolation" ON "ContentAdaptationItems";

CREATE POLICY "ContentAdaptationItems_tenant_isolation" ON "ContentAdaptationItems"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "ContentAdaptationJobs" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "ContentAdaptationJobs" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "ContentAdaptationJobs_tenant_isolation" ON "ContentAdaptationJobs";

CREATE POLICY "ContentAdaptationJobs_tenant_isolation" ON "ContentAdaptationJobs"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "ContentGenerationJobs" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "ContentGenerationJobs" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "ContentGenerationJobs_tenant_isolation" ON "ContentGenerationJobs";

CREATE POLICY "ContentGenerationJobs_tenant_isolation" ON "ContentGenerationJobs"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "CourseIntroductions" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "CourseIntroductions" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "CourseIntroductions_tenant_isolation" ON "CourseIntroductions";

CREATE POLICY "CourseIntroductions_tenant_isolation" ON "CourseIntroductions"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "DialogReviewNotes" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "DialogReviewNotes" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "DialogReviewNotes_tenant_isolation" ON "DialogReviewNotes";

CREATE POLICY "DialogReviewNotes_tenant_isolation" ON "DialogReviewNotes"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "Exercises" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Exercises" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Exercises_tenant_isolation" ON "Exercises";

CREATE POLICY "Exercises_tenant_isolation" ON "Exercises"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "LessonVersions" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "LessonVersions" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "LessonVersions_tenant_isolation" ON "LessonVersions";

CREATE POLICY "LessonVersions_tenant_isolation" ON "LessonVersions"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "Lessons" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Lessons" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Lessons_tenant_isolation" ON "Lessons";

CREATE POLICY "Lessons_tenant_isolation" ON "Lessons"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "OrganizationProfileReplicas" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "OrganizationProfileReplicas" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "OrganizationProfileReplicas_tenant_isolation" ON "OrganizationProfileReplicas";

CREATE POLICY "OrganizationProfileReplicas_tenant_isolation" ON "OrganizationProfileReplicas"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "ProgramEnrollments" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "ProgramEnrollments" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "ProgramEnrollments_tenant_isolation" ON "ProgramEnrollments";

CREATE POLICY "ProgramEnrollments_tenant_isolation" ON "ProgramEnrollments"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "ProgramItems" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "ProgramItems" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "ProgramItems_tenant_isolation" ON "ProgramItems";

CREATE POLICY "ProgramItems_tenant_isolation" ON "ProgramItems"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "ProgramVersions" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "ProgramVersions" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "ProgramVersions_tenant_isolation" ON "ProgramVersions";

CREATE POLICY "ProgramVersions_tenant_isolation" ON "ProgramVersions"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "ReferenceMaterials" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "ReferenceMaterials" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "ReferenceMaterials_tenant_isolation" ON "ReferenceMaterials";

CREATE POLICY "ReferenceMaterials_tenant_isolation" ON "ReferenceMaterials"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "Skills" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Skills" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Skills_tenant_isolation" ON "Skills";

CREATE POLICY "Skills_tenant_isolation" ON "Skills"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "TeamSkillGapDismissals" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "TeamSkillGapDismissals" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "TeamSkillGapDismissals_tenant_isolation" ON "TeamSkillGapDismissals";

CREATE POLICY "TeamSkillGapDismissals_tenant_isolation" ON "TeamSkillGapDismissals"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "Techniques" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Techniques" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Techniques_tenant_isolation" ON "Techniques";

CREATE POLICY "Techniques_tenant_isolation" ON "Techniques"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "Topics" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "Topics" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "Topics_tenant_isolation" ON "Topics";

CREATE POLICY "Topics_tenant_isolation" ON "Topics"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" IS NULL OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "UserDialogScores" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserDialogScores" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserDialogScores_tenant_isolation" ON "UserDialogScores";

CREATE POLICY "UserDialogScores_tenant_isolation" ON "UserDialogScores"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "UserExerciseAttempts" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserExerciseAttempts" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserExerciseAttempts_tenant_isolation" ON "UserExerciseAttempts";

CREATE POLICY "UserExerciseAttempts_tenant_isolation" ON "UserExerciseAttempts"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "UserLessonProgressRecords" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserLessonProgressRecords" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserLessonProgressRecords_tenant_isolation" ON "UserLessonProgressRecords";

CREATE POLICY "UserLessonProgressRecords_tenant_isolation" ON "UserLessonProgressRecords"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "UserSkillProgressRecords" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserSkillProgressRecords" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserSkillProgressRecords_tenant_isolation" ON "UserSkillProgressRecords";

CREATE POLICY "UserSkillProgressRecords_tenant_isolation" ON "UserSkillProgressRecords"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

ALTER TABLE "UserTechniqueProgress" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "UserTechniqueProgress" FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS "UserTechniqueProgress_tenant_isolation" ON "UserTechniqueProgress";

CREATE POLICY "UserTechniqueProgress_tenant_isolation" ON "UserTechniqueProgress"
    USING (COALESCE(NULLIF(current_setting('app.platform_mode', true), ''), 'off') = 'on' OR "OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
    WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);
ROLLBACK;
