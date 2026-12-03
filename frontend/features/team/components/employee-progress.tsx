import { useProgressSummary } from "@/features/skills/hooks/use-progress-summary";
import { useSkills } from "@/features/skills/hooks/use-skill-tree";
import { Icon } from "@/shared/components/icon";
import { useTeamCopy } from "../hooks/use-team-copy";
import { TeamLink, TeamQueryState } from "./team-section";

export function EmployeeProgress() {
    const t = useTeamCopy();
    const progress = useProgressSummary();
    const skills = useSkills();
    const enrolled = skills.data?.filter(skill => !skill.isLocked);
    const summary = progress.data;

    return (
        <div className="min-w-0 space-y-7">
            <section>
                <h2 className="mb-4 text-2xl font-bold tracking-tight">{t.stats}</h2>
                <TeamQueryState loading={progress.isPending} failed={progress.isError} retry={() => void progress.refetch()} />
                {summary && (
                    <dl className="grid gap-3 sm:grid-cols-3">
                        {([
                            [t.lessonsDone, summary.completedLessonCount, "book"],
                            [t.average, summary.averageExerciseScore === null ? "—" : `${summary.averageExerciseScore}%`, "target"],
                            [t.masteredSkills, `${summary.completedSkillCount} / ${summary.totalSkillCount}`, "layers"],
                        ] as const).map(([label, value, icon], index) => (
                            <div key={label} className={`rounded-2xl p-4 ${index === 0 ? "bg-primary-soft text-primary-ink" : "border border-line bg-surface"}`}>
                                <dt className="flex items-center gap-2 text-sm font-semibold"><Icon name={icon} size={16} />{label}</dt>
                                <dd className="mt-4 text-3xl font-bold tracking-tight tabular-nums">{value}</dd>
                            </div>
                        ))}
                    </dl>
                )}
            </section>
            <section className="rounded-2xl border border-line bg-surface p-5">
                <h2 className="text-xl font-bold tracking-tight">{t.bySkill}</h2>
                <TeamQueryState loading={skills.isPending} failed={skills.isError} retry={() => void skills.refetch()} />
                {enrolled?.length === 0 && <p className="mt-3 text-sm text-ink-3">{t.noSkills}</p>}
                <ul className="divide-y divide-line">
                    {enrolled?.map(skill => (
                        <li key={skill.skillId} className="py-3">
                            <div className="mb-2 flex items-baseline justify-between gap-3">
                                <span className="font-semibold">{skill.title}</span>
                                <span className="shrink-0 text-sm tabular-nums text-ink-3">{skill.completedLessonCount} / {skill.totalLessonCount}</span>
                            </div>
                            <progress aria-label={`${skill.title} · ${t.lessonsDone}`} max={Math.max(1, skill.totalLessonCount)} value={skill.completedLessonCount}
                                className="team-progress block h-2 w-full overflow-hidden rounded-full" />
                        </li>
                    ))}
                </ul>
            </section>
            <section>
                <h2 className="mb-2 text-xl font-bold tracking-tight">{t.training}</h2>
                <TeamLink href="/tree" icon="compass">{t.course}</TeamLink>
                <TeamLink href="/dialog-reviews" icon="message">{t.reviews}</TeamLink>
            </section>
        </div>
    );
}
