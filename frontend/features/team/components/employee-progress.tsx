import { useProgressSummary } from "@/features/skills/hooks/use-progress-summary";
import Link from "next/link";
import { useCoursePath } from "@/features/skills/hooks/use-course-path";
import { pathHref } from "@/features/skills/path-blocks";
import { Icon } from "@/shared/components/icon";
import { useTeamCopy } from "../hooks/use-team-copy";
import { TeamLink, TeamQueryState } from "./team-section";

export function EmployeeProgress() {
    const t = useTeamCopy();
    const progress = useProgressSummary();
    const { course, blocks, lessons, failed, loading } = useCoursePath();
    const summary = progress.data;
    const courseLessons = lessons.data;

    return (
        <div className="min-w-0 space-y-7">
            <section>
                <h2 className="mb-4 text-2xl font-bold tracking-tight">{t.stats}</h2>
                <TeamQueryState loading={progress.isPending} failed={progress.isError} retry={() => void progress.refetch()} />
                {summary && (
                    <dl className="grid grid-cols-2 gap-3">
                        {([
                            [t.lessonsDone, summary.completedLessonCount, "book"],
                            [t.average, summary.averageExerciseScore === null ? "—" : `${summary.averageExerciseScore}%`, "target"],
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
                <h2 className="text-xl font-bold tracking-tight">{t.courseProgress}</h2>
                <TeamQueryState loading={loading} failed={!!failed} retry={() => void failed?.refetch()} />
                {!loading && !failed && (!course || !courseLessons?.length) && <p className="mt-3 text-sm text-ink-3">{t.noLessons}</p>}
                {!loading && !failed && course && !!courseLessons?.length && (
                    <ul className="divide-y divide-line">
                        {(blocks.length ? blocks : [undefined]).map(block => {
                            const items = block ? block.lessons ?? [] : courseLessons;
                            const completed = items.filter(lesson => lesson.status === "completed").length;
                            const title = block ? (block.number === null ? t.intro : `${t.block} ${block.number} · ${block.title}`) : course.title;
                            return (
                                <li key={block?.topicId ?? course.skillId} className="py-3">
                                    <div className="mb-2 flex items-baseline justify-between gap-3">
                                        <Link href={pathHref(course.slug, block)} className="font-semibold hover:underline">{title}</Link>
                                        <span className="shrink-0 text-sm tabular-nums text-ink-3">{completed} / {items.length}</span>
                                    </div>
                                    <progress aria-label={`${title} · ${t.lessonsDone}`} max={Math.max(1, items.length)} value={completed}
                                        className="team-progress block h-2 w-full overflow-hidden rounded-full" />
                                </li>
                            );
                        })}
                    </ul>
                )}
            </section>
            <section>
                <h2 className="mb-2 text-xl font-bold tracking-tight">{t.training}</h2>
                <TeamLink href="/tree" icon="compass">{t.course}</TeamLink>
                <TeamLink href="/dialog-reviews" icon="message">{t.reviews}</TeamLink>
            </section>
        </div>
    );
}
