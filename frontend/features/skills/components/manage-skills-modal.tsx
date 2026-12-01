"use client";

import { Modal } from "@/shared/components/modal";
import type { SkillTreeNode } from "@/features/skills/hooks/use-skill-tree";

const ALWAYS_ENROLLED_SLUG = "sales-basics";

const copy = {
    ru: {
        title: "Управление навыками",
        close: "Закрыть",
        summary: (selected: number, total: number, completed: number) =>
            `Выбрано ${selected} из ${total}. Завершено ${completed}.`,
        core: "Основной навык, всегда включён",
        locked: "Не выбран",
        available: "Доступен",
        in_progress: "В процессе",
        completed: "Завершён",
        lessons: "Уроки",
        saving: "Сохраняем выбор…",
        error: "Не удалось сохранить выбор. Попробуйте ещё раз.",
    },
    en: {
        title: "Manage skills",
        close: "Close",
        summary: (selected: number, total: number, completed: number) =>
            `${selected} of ${total} selected. ${completed} completed.`,
        core: "Core skill, always included",
        locked: "Not selected",
        available: "Available",
        in_progress: "In progress",
        completed: "Completed",
        lessons: "Lessons",
        saving: "Saving changes…",
        error: "Couldn’t save your selection. Try again.",
    },
};

interface ManageSkillsModalProps {
    skills: SkillTreeNode[];
    language?: keyof typeof copy;
    onToggle: (slug: string) => void;
    isSaving: boolean;
    isError: boolean;
    onClose: () => void;
}

export function ManageSkillsModal({
    skills, language = "ru", onToggle, isSaving, isError, onClose,
}: ManageSkillsModalProps) {
    const text = copy[language];
    const enrolledCount = skills.filter((skill) => skill.status !== "locked").length;
    const completedCount = skills.filter((skill) => skill.status === "completed").length;
    const sortedSkills = [...skills].sort((a, b) =>
        Number(a.status === "locked") - Number(b.status === "locked") || a.sortOrder - b.sortOrder
    );

    return (
        <Modal open onClose={onClose} title={text.title} closeLabel={text.close}>
            <p className="mb-2 text-sm text-ink-3">{text.summary(enrolledCount, skills.length, completedCount)}</p>
            <ul className="divide-y divide-line-2">
                {sortedSkills.map((skill) => {
                    const core = skill.slug === ALWAYS_ENROLLED_SLUG;
                    const enrolled = core || skill.status !== "locked";
                    const percent = skill.totalLessonCount > 0
                        ? Math.min(100, Math.round(100 * skill.completedLessonCount / skill.totalLessonCount))
                        : 0;
                    const status = core ? text.core : text[skill.status];
                    const descriptionId = `enrollment-status-${skill.skillId}`;
                    return (
                        <li key={skill.skillId} className="py-4">
                            <div className="flex items-center justify-between gap-4">
                                <div className="min-w-0">
                                    <p className="text-base leading-tight font-bold text-ink [overflow-wrap:anywhere]">{skill.title}</p>
                                    <p id={descriptionId} className="mt-1 text-xs text-ink-3">{status}</p>
                                </div>
                                <button
                                    type="button"
                                    role="switch"
                                    aria-checked={enrolled}
                                    aria-label={skill.title}
                                    aria-describedby={descriptionId}
                                    disabled={core || isSaving}
                                    onClick={() => onToggle(skill.slug)}
                                    className="group flex min-h-11 w-12 shrink-0 items-center justify-center rounded-full focus-visible:outline-2 focus-visible:outline-offset-1 focus-visible:outline-ink disabled:cursor-default"
                                >
                                    <span aria-hidden="true" className="flex w-11 items-center rounded-full bg-ink-3 p-1 group-aria-checked:bg-primary group-disabled:opacity-65">
                                        <span className="size-4 rounded-full bg-white group-aria-checked:translate-x-5 group-aria-checked:bg-on-primary motion-safe:transition-transform" />
                                    </span>
                                </button>
                            </div>
                            <div className="mt-2 flex items-baseline justify-between gap-2 text-xs text-ink-3 tabular-nums">
                                <span>{text.lessons} {skill.completedLessonCount} / {skill.totalLessonCount}</span>
                                <span aria-hidden="true">{percent}%</span>
                            </div>
                            <progress
                                aria-label={`${skill.title} — ${text.lessons}`}
                                max={100}
                                value={percent}
                                className="mt-1.5 block h-1 w-full appearance-none overflow-hidden rounded-full border-0 bg-bg-2 [&::-moz-progress-bar]:rounded-full [&::-moz-progress-bar]:bg-success [&::-webkit-progress-bar]:bg-bg-2 [&::-webkit-progress-value]:rounded-full [&::-webkit-progress-value]:bg-success"
                            />
                        </li>
                    );
                })}
            </ul>
            {isSaving && <p role="status" className="mt-1 text-sm text-ink-3">{text.saving}</p>}
            {isError && <p role="alert" className="mt-2 rounded-xl bg-bad-soft p-3 text-sm text-ink">{text.error}</p>}
        </Modal>
    );
}
