"use client";

import { useAdminText } from "@/features/admin/hooks/use-admin-text";
import { AiDialogueContent, inputCls, labelCls, textareaCls } from "./types";

interface Props {
    content: AiDialogueContent;
    onChange: (c: AiDialogueContent) => void;
}

export function AiDialogEditor({ content, onChange }: Props) {
    const tr = useAdminText();
    const criteria = content.success_criteria ?? [];

    function addCriterion() {
        onChange({ ...content, success_criteria: [...criteria, ""] });
    }

    function updateCriterion(index: number, value: string) {
        onChange({ ...content, success_criteria: criteria.map((c, i) => i === index ? value : c) });
    }

    function removeCriterion(index: number) {
        onChange({ ...content, success_criteria: criteria.filter((_, i) => i !== index) });
    }

    return (
        <div className="space-y-3">
            <label className="block">
                <span className={labelCls}>{tr("Persona (AI character description)")}</span>
                <textarea
                    rows={3}
                    className={textareaCls}
                    value={content.persona}
                    onChange={(e) => onChange({ ...content, persona: e.target.value })}
                    placeholder={tr("Sceptical IT director, responds briefly and is in a hurry…")}
                />
            </label>

            <label className="block">
                <span className={labelCls}>Голос собеседника</span>
                <select className={inputCls} value={content.partner_voice ?? ""}
                    onChange={(event) => {
                        const voice = event.target.value;
                        onChange({ ...content, partner_voice: voice === "male" || voice === "female" ? voice : undefined });
                    }}>
                    <option value="">Голос по умолчанию</option>
                    <option value="male">Мужской</option>
                    <option value="female">Женский</option>
                </select>
            </label>

            <label className="block">
                <span className={labelCls}>{tr("Scenario")}</span>
                <input
                    className={inputCls}
                    value={content.scenario}
                    onChange={(e) => onChange({ ...content, scenario: e.target.value })}
                    placeholder={tr("Discovery call with an IT director")}
                />
            </label>

            <label className="block">
                <span className={labelCls}>{tr("Context (optional background)")}</span>
                <textarea
                    rows={2}
                    className={textareaCls}
                    value={content.context ?? ""}
                    onChange={(e) => onChange({ ...content, context: e.target.value })}
                />
            </label>

            <label className="block">
                <span className={labelCls}>{tr("Max turns")}</span>
                <input
                    type="number"
                    min={1}
                    className={inputCls}
                    value={content.max_turns ?? 6}
                    onChange={(e) => onChange({ ...content, max_turns: Number(e.target.value) || 6 })}
                />
            </label>

            <div>
                <div className="flex items-center justify-between mb-1">
                    <span className={labelCls}>{tr("Success criteria")}</span>
                    <button type="button" onClick={addCriterion} className="text-xs text-ink-3 hover:text-ink">
                        {tr("+ Add criterion")}
                    </button>
                </div>
                {criteria.map((crit: string, i: number) => (
                    <div key={i} className="flex items-center gap-2 mt-1">
                        <input
                            className={inputCls}
                            value={crit}
                            onChange={(e) => updateCriterion(i, e.target.value)}
                            placeholder={tr("Criterion {0}", i + 1)}
                        />
                        <button type="button" onClick={() => removeCriterion(i)} className="text-xs text-bad shrink-0">
                            ×
                        </button>
                    </div>
                ))}
            </div>

            <label className="block">
                <span className={labelCls}>{tr("Per-exercise AI prompt (optional addendum)")}</span>
                <textarea
                    rows={2}
                    className={textareaCls}
                    value={content.ai_prompt ?? ""}
                    onChange={(e) => onChange({ ...content, ai_prompt: e.target.value })}
                    placeholder={tr("Extra instructions appended to the global type prompt for AI grading…")}
                />
            </label>
        </div>
    );
}
