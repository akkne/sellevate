import Link from "next/link";
import type { SkillTreeNode } from "@/features/skills/hooks/use-skill-tree";
import { ErrorState } from "@/shared/components/error-state";
import { Icon } from "@/shared/components/icon";

const copy = {
    ru: {
        title: "Изучаемые навыки",
        manage: "Управлять",
        lessons: "Уроки",
        loading: "Загрузка навыков",
        error: "Не удалось загрузить навыки",
        retryMessage: "Проверьте подключение и попробуйте ещё раз.",
        retry: "Повторить",
        emptyCatalog: "В каталоге пока нет навыков. Обратитесь к администратору.",
        emptySelection: "Выберите навыки для изучения с помощью кнопки «Управлять».",
    },
    en: {
        title: "Skills in training",
        manage: "Manage",
        lessons: "Lessons",
        loading: "Loading skills",
        error: "Couldn’t load skills",
        retryMessage: "Check your connection and try again.",
        retry: "Try again",
        emptyCatalog: "There are no skills in the catalog yet. Contact your administrator.",
        emptySelection: "Select Manage to choose the skills you want to practice.",
    },
};

interface ProfileSkillsProps {
    skills: readonly SkillTreeNode[];
    language: keyof typeof copy;
    loading: boolean;
    error: boolean;
    hasSkills: boolean;
    onRetry: () => void;
    onManage: () => void;
}

export function ProfileSkills({ skills, language, loading, error, hasSkills, onRetry, onManage }: ProfileSkillsProps) {
    const text = copy[language];
    return (
        <section aria-labelledby="profile-skills-heading" className="min-w-0 rounded-[24px] border border-line bg-surface px-5 py-4 shadow-(--sh-1) sm:px-7 sm:py-5">
            <div className="mb-2 flex flex-wrap items-center justify-between gap-x-4 gap-y-1">
                <h2 id="profile-skills-heading" className="text-[1.4rem] leading-tight font-bold tracking-tight text-ink">
                    {text.title}
                </h2>
                {hasSkills && (
                    <button type="button" onClick={onManage} className="inline-flex min-h-10 items-center rounded-full px-2 text-sm font-semibold text-ink-secondary hover:bg-surface-3 hover:text-ink focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ink">
                        {text.manage}
                    </button>
                )}
            </div>
            {loading ? (
                <div role="status" className="space-y-3 py-3">
                    <span className="sr-only">{text.loading}</span>
                    {[0, 1, 2].map((i) => <div key={i} className="h-16 rounded-xl bg-surface-3 motion-safe:animate-pulse" />)}
                </div>
            ) : error ? (
                <ErrorState compact title={text.error} message={text.retryMessage} retryLabel={text.retry} onRetry={onRetry} />
            ) : skills.length === 0 ? (
                <p className="py-5 text-sm text-ink-3">{hasSkills ? text.emptySelection : text.emptyCatalog}</p>
            ) : (
                <ul className="divide-y divide-line-2">
                    {skills.map((skill) => {
                        const { completedLessonCount, totalLessonCount } = skill;
                        const percent = totalLessonCount > 0
                            ? Math.min(100, Math.round(100 * completedLessonCount / totalLessonCount))
                            : 0;

                        return (
                            <li key={skill.skillId}>
                                <Link
                                    href={`/skill/${skill.slug}`}
                                    className="group -mx-2 grid grid-cols-[minmax(0,1fr)_auto] items-center gap-3 rounded-xl px-2 py-4 hover:bg-surface-2 focus-visible:outline-2 focus-visible:outline-offset-1 focus-visible:outline-ink sm:gap-4"
                                >
                                    <div className="min-w-0">
                                        <p className="text-base leading-snug font-bold text-ink [overflow-wrap:anywhere]">{skill.title}</p>
                                        <div className="mt-1 flex flex-wrap items-baseline justify-between gap-x-2 text-xs font-medium text-ink-3 tabular-nums">
                                            <span>{text.lessons} {completedLessonCount} / {totalLessonCount}</span>
                                            <span aria-hidden="true" className="font-semibold text-ink-2">{percent}%</span>
                                        </div>
                                        <progress
                                            aria-label={`${skill.title} — ${text.lessons}`}
                                            value={percent}
                                            max={100}
                                            className="mt-1.5 block h-1 w-full appearance-none overflow-hidden rounded-full border-0 bg-bg-2 [&::-moz-progress-bar]:rounded-full [&::-moz-progress-bar]:bg-success [&::-webkit-progress-bar]:bg-bg-2 [&::-webkit-progress-value]:rounded-full [&::-webkit-progress-value]:bg-success"
                                        />
                                    </div>
                                    <Icon name="chevron-right" size="sm" className="text-ink-3 group-hover:text-ink" />
                                </Link>
                            </li>
                        );
                    })}
                </ul>
            )}
        </section>
    );
}
