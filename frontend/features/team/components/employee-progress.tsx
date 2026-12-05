import Link from "next/link";
import { CoverArtwork } from "@/features/skills/components/skill-cover";
import { useCoursePath } from "@/features/skills/hooks/use-course-path";
import { useProgressSummary } from "@/features/skills/hooks/use-progress-summary";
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
        <div className="min-w-0 space-y-5">
            <section className="team-panel">
                <h2 className="team-heading">{t.stats}</h2>
                <TeamQueryState loading={progress.isPending} failed={progress.isError} retry={() => void progress.refetch()} />
                {summary && (
                    <dl className="mt-4 grid grid-cols-2 divide-x divide-line border-t border-line pt-4">
                        {([
                            [t.lessonsDone, summary.completedLessonCount, "book"],
                            [t.average, summary.averageExerciseScore === null ? "—" : `${summary.averageExerciseScore}%`, "target"],
                        ] as const).map(([label, value, icon]) => (
                            <div key={label} className="flex min-w-0 flex-col-reverse gap-2 first:pe-4 last:ps-5">
                                <dt className="flex items-center gap-2 text-xs leading-snug font-semibold text-ink-secondary sm:text-sm">
                                    <Icon name={icon} size={16} className="shrink-0 text-team-ink" />{label}
                                </dt>
                                <dd className="text-[clamp(2.8rem,4.4vw,4rem)] leading-none font-extrabold tracking-[-.065em] text-team-ink tabular-nums">{value}</dd>
                            </div>
                        ))}
                    </dl>
                )}
            </section>
            <section className="team-panel">
                <h2 className="team-heading">{t.courseProgress}</h2>
                <TeamQueryState loading={loading} failed={!!failed} retry={() => void failed?.refetch()} />
                {!loading && !failed && (!course || !courseLessons?.length) && <p className="mt-3 text-sm text-ink-3">{t.noLessons}</p>}
                {!loading && !failed && course && !!courseLessons?.length && (
                    <ul className="mt-3 divide-y divide-line">
                        {blocks.map(block => {
                            const items = block.lessons ?? [];
                            const completed = items.filter(lesson => lesson.status === "completed").length;
                            const title = `${t.block} ${block.number} · ${block.title}`;
                            return (
                                <li key={block.topicId}>
                                    <Link href={pathHref(course.slug, block)} aria-label={title} aria-describedby={`team-block-count-${block.topicId}`}
                                        className="group flex items-center gap-3 rounded-lg py-3 focus-visible:outline-team-ink! sm:gap-4">
                                        <span aria-hidden="true" className="relative isolate grid size-11 shrink-0 place-items-center overflow-hidden rounded-xl bg-path-forest text-lg font-extrabold tracking-tight text-white tabular-nums sm:size-12">
                                            <CoverArtwork blockNumber={block.number} className="w-full brightness-200" />
                                            {String(block.number).padStart(2, "0")}
                                        </span>
                                        <span className="min-w-0 flex-1">
                                            <span className="block text-sm leading-tight font-bold [overflow-wrap:anywhere] group-hover:text-team-ink sm:text-base">{block.title}</span>
                                            <span className="mt-2 flex items-center gap-3">
                                                <span aria-hidden="true" className="flex w-full max-w-36 gap-1">
                                                    {items.map(lesson => <span key={lesson.lessonId}
                                                        className={`h-1.5 min-w-0 flex-1 rounded-sm ${lesson.status === "completed" ? "bg-team-ink" : "bg-team-track"}`} />)}
                                                </span>
                                                <span id={`team-block-count-${block.topicId}`} className="shrink-0 text-xs font-semibold text-ink-3 tabular-nums">
                                                    {completed} / {items.length}<span className="sr-only"> {t.lessonsDone}</span>
                                                </span>
                                            </span>
                                        </span>
                                        <Icon name="chevron-right" size={16} className="shrink-0 text-ink-3 group-hover:text-team-ink" />
                                    </Link>
                                </li>
                            );
                        })}
                    </ul>
                )}
            </section>
            <section className="team-panel">
                <h2 className="team-heading">{t.training}</h2>
                <div className="mt-3 grid gap-x-4 gap-y-1 sm:grid-cols-2">
                    <TeamLink href="/tree" icon="compass">{t.course}</TeamLink>
                    <TeamLink href="/dialog-reviews" icon="message">{t.reviews}</TeamLink>
                </div>
            </section>
        </div>
    );
}
