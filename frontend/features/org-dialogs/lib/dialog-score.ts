/**
 * O5–O7 grade the same conversation on two different scales, and this file is the single place the
 * panel reconciles them.
 *
 * `GET /admin/dialog-sessions` and `maxScore` use AI grades on a 0–10 scale.
 * Learning records the result on a 0–100 scale for review notes and assignment thresholds.
 * The panel uses that scale throughout.
 */

/** `DialogScoreScale.LearningServiceScaleFactor`. */
export const DIALOG_SCORE_SCALE_FACTOR = 10;

export const MINIMUM_PANEL_SCORE = 0;
export const MAXIMUM_PANEL_SCORE = 100;

/** An AI grade as the panel shows it. Null stays null — an ungraded conversation has no zero. */
export function toPanelScore(aiServiceScore: number | null | undefined): number | null {
    if (aiServiceScore === null || aiServiceScore === undefined) return null;
    return aiServiceScore * DIALOG_SCORE_SCALE_FACTOR;
}

/**
 * The `maxScore` value to send for a ceiling the РОП picked on the panel's scale.
 *
 * Floored rather than rounded: «не выше 60» must never return a conversation graded above 60, and
 * the granularity that costs is exactly why the filter offers whole tens and nothing between them.
 */
export function toApiMaximumScore(panelMaximumScore: number): number {
    return Math.floor(panelMaximumScore / DIALOG_SCORE_SCALE_FACTOR);
}

/**
 * The ceilings the filter offers. Ten values because the underlying grade has eleven — anything
 * finer would be a control that silently rounds what the person typed.
 */
export const PANEL_SCORE_CEILING_CHOICES = [10, 20, 30, 40, 50, 60, 70, 80, 90, 100] as const;

/**
 * §2 O5: «Фильтр "оценка не выше" — главный элемент экрана, и он преднастроен на 60». A list of
 * every conversation is not an agenda; a list of the bad ones is.
 */
export const DEFAULT_PANEL_SCORE_CEILING = 60;

/**
 * Colour for a grade on the panel's scale. The bands follow the learner-facing wording in
 * `features/dialog/components/feedback-modal.tsx` («Провал/Слабо» ≤ 4, «Нормально» ≤ 6) so the two
 * sides of the product do not disagree about whether a conversation went badly.
 */
export function resolvePanelScoreTone(panelScore: number | null): "neutral" | "bad" | "warn" | "good" {
    if (panelScore === null) return "neutral";
    if (panelScore <= 40) return "bad";
    if (panelScore <= 60) return "warn";
    return "good";
}

/** A grade for display, or an em dash — never «0», which reads as a grade that was given. */
export function formatPanelScore(panelScore: number | null): string {
    return panelScore === null ? "—" : String(panelScore);
}
