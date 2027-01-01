/**
 * Wire shapes for the two override families the organization panel shows in one table
 * (docs/product/team.md O14/O15, docs/product/generation.md §2.6).
 *
 * Learning provides `ContentOverrideDto` and AI provides `DialogModeOverrideDto`.
 */

/** `Sellevate.Learning.Features.Content.Models.ContentOverrideKinds`. */
export const LEARNING_OVERRIDE_KINDS = ["lessons", "techniques", "reference-materials"] as const;

export type LearningOverrideKind = (typeof LEARNING_OVERRIDE_KINDS)[number];

/** Dialog modes have their own override contract in AI. */
export const DIALOG_MODE_OVERRIDE_KIND = "modes";

export const OVERRIDE_KINDS = [...LEARNING_OVERRIDE_KINDS, DIALOG_MODE_OVERRIDE_KIND] as const;

export type OverrideKind = (typeof OVERRIDE_KINDS)[number];

export function isOverrideKind(value: string): value is OverrideKind {
    return (OVERRIDE_KINDS as readonly string[]).includes(value);
}

export function isLearningOverrideKind(value: string): value is LearningOverrideKind {
    return (LEARNING_OVERRIDE_KINDS as readonly string[]).includes(value);
}

/**
 * `ContentOverrideDto`. `isStale` is computed by the server on every read and stored nowhere — the
 * client neither caches it nor derives one of its own.
 */
export interface ContentOverrideSummary {
    kind: LearningOverrideKind;
    overrideId: string;
    baseId: string;
    title: string;
    isStale: boolean;
    /** Lesson: the forked `LessonVersion` id. Technique/reference: the base's content hash. */
    forkedFrom: string | null;
    /** The same pointer for the base as it stands now. Null when the base has never been published. */
    baseCurrent: string | null;
}

/**
 * `ContentOverrideReviewDto`. Three raw documents and nothing pre-merged: the API returns no diff,
 * deliberately, and neither does this client (docs/product/team.md §7).
 */
export interface ContentOverrideReview {
    summary: ContentOverrideSummary;
    override: unknown;
    /** Populated for lessons only — the other families have no version table to point back at. */
    baseAtFork: unknown;
    baseCurrent: unknown;
}

/** `DialogModeOverrideDto` (AI). */
export interface DialogModeOverrideSummary {
    overrideId: string;
    baseModeId: string;
    bundleId: string;
    key: string;
    title: string;
    isStale: boolean;
    forkedFromHash: string | null;
    baseCurrentHash: string | null;
}

/** `DialogModeOverrideReviewDto` (AI). Two prompts per side, unmerged. */
export interface DialogModeOverrideReview {
    summary: DialogModeOverrideSummary;
    overrideChatSystemPrompt: string;
    overrideFeedbackSystemPrompt: string;
    baseChatSystemPrompt: string | null;
    baseFeedbackSystemPrompt: string | null;
}

/** `AdminDialogModeDto` — what `PUT /admin/dialog/overrides/modes/{id}` answers with. */
export interface AdminDialogMode {
    id: string;
    key: string;
    title: string;
    chatSystemPrompt: string | null;
    feedbackSystemPrompt: string | null;
}
