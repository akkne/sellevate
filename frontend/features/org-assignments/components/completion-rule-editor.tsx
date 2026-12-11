"use client";

import type { AssignmentContentKind } from "@/features/assignments/utils/completion-rule";
import { COMPLETION_RULE_LIMITS, type CompletionRuleDraft } from "../utils/completion-rule-draft";

interface CompletionRuleEditorProps {
    draft: CompletionRuleDraft;
    contentKinds: AssignmentContentKind[];
    onChange: (draft: CompletionRuleDraft) => void;
    disabled?: boolean;
    error?: string | null;
}

export function CompletionRuleEditor({ draft, contentKinds, onChange, disabled, error }: CompletionRuleEditorProps) {
    if (draft.kind === "none") {
        return <p className="text-sm text-ink-2">Добавьте урок или разговор в шаге 2, чтобы задать условие выполнения.</p>;
    }

    const mixed = contentKinds.includes("dialog_scenario") && contentKinds.includes("lesson_version");
    return <div className="flex flex-col items-start gap-3">
        {mixed && <fieldset disabled={disabled}>
            <legend className="mb-2 text-sm text-ink-2">По чему засчитать задание?</legend>
            <div className="flex flex-wrap gap-2">
                {(["dialog_score", "exercise_accuracy"] as const).map(kind =>
                    <label className="assignment-option" key={kind}>
                        <input type="radio" name="completion-rule-kind" checked={draft.kind === kind}
                            onChange={() => onChange({ ...draft, kind })} />
                        {kind === "dialog_score" ? "По разговорам" : "По упражнениям"}
                    </label>)}
            </div>
        </fieldset>}
        {draft.kind === "dialog_score" ? <div className="flex flex-wrap gap-4">
            <label className="grid gap-1.5 text-sm text-ink-2">Количество разговоров
                <input type="number" className="w-24 rounded-lg bg-surface px-3 py-2 text-ink" disabled={disabled}
                    min={COMPLETION_RULE_LIMITS.requiredCount.minimum} max={COMPLETION_RULE_LIMITS.requiredCount.maximum}
                    value={draft.requiredCount || ""} onChange={event => onChange({ ...draft, requiredCount: Number(event.target.value) })} />
            </label>
            <label className="grid gap-1.5 text-sm text-ink-2">Минимальная оценка из 100
                <input type="number" className="w-24 rounded-lg bg-surface px-3 py-2 text-ink" disabled={disabled}
                    min={COMPLETION_RULE_LIMITS.minimumScore.minimum} max={COMPLETION_RULE_LIMITS.minimumScore.maximum}
                    value={draft.minimumScore || ""} onChange={event => onChange({ ...draft, minimumScore: Number(event.target.value) })} />
            </label>
        </div> : <label className="grid gap-1.5 text-sm text-ink-2">Минимальная точность упражнений, %
            <input type="number" className="w-24 rounded-lg bg-surface px-3 py-2 text-ink" disabled={disabled}
                min={COMPLETION_RULE_LIMITS.minimumAccuracyPercent.minimum} max={COMPLETION_RULE_LIMITS.minimumAccuracyPercent.maximum}
                value={draft.minimumAccuracyPercent || ""} onChange={event => onChange({ ...draft, minimumAccuracyPercent: Number(event.target.value) })} />
        </label>}
        {mixed && <p className="text-xs text-ink-3">{draft.kind === "dialog_score"
            ? "Упражнения останутся для дополнительной практики."
            : "Разговоры останутся для дополнительной практики."}</p>}
        {error && <p role="alert" className="text-sm text-bad">{error}</p>}
    </div>;
}
