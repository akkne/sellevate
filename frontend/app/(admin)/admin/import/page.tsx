"use client";

import { useAdminText } from "@/features/admin/hooks/use-admin-text";
import { getAdminText } from "@/features/admin/lib/admin-language";
import { useState } from "react";
import { ImportPanel } from "@/features/admin/components/import-panel";
import { useImportBundle, fetchBundleExport } from "@/features/admin/hooks/use-admin";
import { downloadJson, todayStamp } from "@/features/admin/lib/download-json";
import {
    EXERCISE_TYPES,
    validateExerciseContent,
    type ExerciseType,
} from "@/features/admin/components/exercise-editors";

/**
 * Client-side validation of a bundle file before upload. Mirrors the backend
 * shape checks so an admin sees problems (and a path to each) without a round
 * trip. Returns a flat list of human-readable problems; empty == valid.
 */
function validateBundle(parsed: unknown): string[] {
    const tr = getAdminText();
    const errors: string[] = [];
    // The server reads order fields with GetInt32(), which rejects non-integers
    // (e.g. 1.5) — mirror that here so the client doesn't pass data the server fails.
    const isInt = (value: unknown): boolean => typeof value === "number" && Number.isInteger(value);

    const root = parsed as Record<string, unknown> | unknown[];
    const skills = Array.isArray(root) ? root : (root as Record<string, unknown>)?.skills;
    if (!Array.isArray(skills)) {
        return [tr("Root must be an object { \"skills\": [...] } or an array of skills.")];
    }

    skills.forEach((skill, si) => {
        const s = skill as Record<string, unknown>;
        const skillName = typeof s?.iconicName === "string" ? s.iconicName : `#${si + 1}`;
        if (typeof s?.iconicName !== "string" || !s.iconicName.trim()) errors.push(tr("Skill {0}: iconicName is required.", skillName));
        if (typeof s?.title !== "string" || !s.title.trim()) errors.push(tr("Skill {0}: title is required.", skillName));
        if (!isInt(s?.orderInTree)) errors.push(tr("Skill {0}: orderInTree must be an integer.", skillName));

        const topics = s?.topics;
        if (topics !== undefined && !Array.isArray(topics)) {
            errors.push(tr("Skill {0}: topics must be an array.", skillName));
            return;
        }
        (Array.isArray(topics) ? topics : []).forEach((topic, ti) => {
            const t = topic as Record<string, unknown>;
            const topicName = typeof t?.iconicName === "string" ? t.iconicName : `#${ti + 1}`;
            if (typeof t?.iconicName !== "string" || !t.iconicName.trim()) errors.push(tr("Skill {0} › topic {1}: iconicName is required.", skillName, topicName));
            if (typeof t?.title !== "string" || !t.title.trim()) errors.push(tr("Skill {0} › topic {1}: title is required.", skillName, topicName));
            if (!isInt(t?.orderInSkill)) errors.push(tr("Skill {0} › topic {1}: orderInSkill must be an integer.", skillName, topicName));

            const lessons = t?.lessons;
            if (lessons !== undefined && !Array.isArray(lessons)) {
                errors.push(tr("Skill {0} › topic {1}: lessons must be an array.", skillName, topicName));
                return;
            }
            (Array.isArray(lessons) ? lessons : []).forEach((lesson, li) => {
                const l = lesson as Record<string, unknown>;
                const lessonName = typeof l?.title === "string" ? l.title : `#${li + 1}`;
                if (typeof l?.title !== "string" || !l.title.trim()) errors.push(tr("Topic {0} › lesson #{1}: title is required.", topicName, li + 1));
                if (!isInt(l?.orderInTopic)) errors.push(tr("Topic {0} › lesson {1}: orderInTopic must be an integer.", topicName, lessonName));

                const exercises = l?.exercises;
                if (exercises !== undefined && !Array.isArray(exercises)) {
                    errors.push(tr("Topic {0} › lesson {1}: exercises must be an array.", topicName, lessonName));
                    return;
                }
                (Array.isArray(exercises) ? exercises : []).forEach((exercise, ei) => {
                    const e = exercise as Record<string, unknown>;
                    const type = e?.type as ExerciseType;
                    if (!EXERCISE_TYPES.includes(type)) {
                        errors.push(tr("Lesson {0} › exercise #{1}: unknown type \"{2}\".", lessonName, ei + 1, String(e?.type)));
                        return;
                    }
                    if (!isInt(e?.orderInLesson)) errors.push(tr("Lesson {0} › exercise #{1}: orderInLesson must be an integer.", lessonName, ei + 1));
                    const contentProblems = validateExerciseContent(type, e?.content);
                    contentProblems.forEach((p) => errors.push(tr("Lesson {0} › exercise #{1} ({2}): {3}", lessonName, ei + 1, type, p)));
                });
            });
        });
    });

    return errors;
}

export default function AdminBundleImportPage() {
    const tr = useAdminText();
    const importBundle = useImportBundle();
    const [isExporting, setIsExporting] = useState(false);

    async function handleExport() {
        setIsExporting(true);
        try {
            downloadJson(await fetchBundleExport(), `content_bundle_${todayStamp()}.json`);
        } finally {
            setIsExporting(false);
        }
    }

    return (
        <div className="max-w-3xl">
            <div className="mb-6 flex items-start justify-between gap-3">
                <div>
                    <h1 className="text-xl font-semibold text-ink">{tr("Bundle Import")}</h1>
                    <p className="text-sm text-ink-3 mt-1">
                        {tr("Import an entire content tree from a single JSON file:")}{" "}
                        <strong>{tr("skill → topics → lessons → exercises")}</strong>{tr(". Everything is upserted idempotently (skills/topics by")} <code className="font-mono text-xs">iconicName</code>{tr(", lessons by title within their topic, exercises by")}{" "}
                        <code className="font-mono text-xs">orderInLesson</code> {tr("within their lesson), so re-importing the same file is safe. Exercise content is validated per type before anything is written.")}
                    </p>
                </div>
                <button
                    onClick={handleExport}
                    disabled={isExporting}
                    className="shrink-0 px-4 py-2 text-sm border border-line text-ink-3 rounded-md hover:bg-bg-2 disabled:opacity-40 transition-colors"
                >
                    {isExporting ? tr("Exporting...") : tr("Export tree")}
                </button>
            </div>

            <ImportPanel
                title={tr("Import full skill tree")}
                description={tr("JSON: { \"skills\": [{ ..., \"topics\": [{ ..., \"lessons\": [{ ..., \"exercises\": [...] }] }] }] }")}
                getTemplate={fetchBundleExport}
                templateFilename="content_bundle_template.json"
                validate={validateBundle}
                onImport={async ({ text }) => {
                    const file = new File([text], "bundle.json", { type: "application/json" });
                    const result = await importBundle.mutateAsync(file);
                    return {
                        created:
                            result.skillsCreated + result.topicsCreated +
                            result.lessonsCreated + result.exercisesCreated,
                        updated:
                            result.skillsUpdated + result.topicsUpdated +
                            result.lessonsUpdated + result.exercisesUpdated,
                        errors: result.errors,
                        detail: (tr) =>
                            tr("Skills {0}/{1} · ", result.skillsCreated, result.skillsUpdated) +
                            tr("Topics {0}/{1} · ", result.topicsCreated, result.topicsUpdated) +
                            tr("Lessons {0}/{1} · ", result.lessonsCreated, result.lessonsUpdated) +
                            tr("Exercises {0}/{1} (created/updated)", result.exercisesCreated, result.exercisesUpdated),
                    };
                }}
            />
        </div>
    );
}
