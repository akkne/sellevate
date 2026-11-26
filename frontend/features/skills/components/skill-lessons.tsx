"use client";

import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import { useLessonsForSkill, type LessonSummary } from "@/features/exercise/hooks/use-lesson";
import type { SkillTreeNode } from "@/features/skills/hooks/use-skill-tree";
import type { PathCopy } from "@/features/skills/constants/path-copy";
import { Icon } from "@/shared/components/icon";
import { ErrorState } from "@/shared/components/error-state";

function LessonRow({ lesson, index, next, copy }: {
    lesson: LessonSummary; index: number; next: boolean; copy: PathCopy;
}) {
    const locked = lesson.status === "locked";
    const done = lesson.status === "completed";
    const action = done ? copy.repeat : lesson.status === "in_progress" ? copy.resume : copy.start;

    const frame = locked
        ? "rounded-2xl border border-path-locked-border bg-path-locked"
        : next ? "rounded-2xl border border-line-strong bg-surface" : "border-b border-line-strong";

    return (
        <li data-next={next || undefined} className="relative grid grid-cols-[1.75rem_minmax(0,1fr)] items-center gap-2.5 sm:grid-cols-[2.25rem_minmax(0,1fr)] sm:gap-4">
            <span aria-hidden="true" className={`relative z-1 grid size-7 place-items-center justify-self-center rounded-full border-4 border-path-canvas sm:size-8 ${next || done ? "bg-ink-heading text-surface" : "bg-path-canvas text-ink-3"}`}>
                {done ? <Icon name="check" size={15} /> : next ? <Icon name="play" size={13} /> : <span className="size-2 rounded-full border border-current bg-path-canvas" />}
            </span>
            <div className={`path-tl-card flex min-w-0 flex-wrap items-center gap-x-4 gap-y-3 px-4 py-4 sm:px-5 sm:py-5 ${frame}`}>
                <div className="min-w-0 flex-1 basis-44">
                    <div className="flex flex-wrap items-center gap-x-2 gap-y-1 text-xs font-semibold text-ink-3">
                        <span>{copy.lesson} {index + 1}</span>
                        <span aria-hidden="true">·</span>
                        <span>{lesson.kind === "theory" ? copy.theory : copy.practice}</span>
                    </div>
                    <h3 className="mt-1.5 text-[17px] leading-snug font-semibold tracking-tight text-ink-heading [overflow-wrap:anywhere] sm:text-xl">{lesson.title}</h3>
                    {done && <span className="mt-1 block text-xs text-ink-3">{copy.completed} · {copy.result} {lesson.bestScore}%</span>}
                    {lesson.status === "in_progress" && <span className="mt-1 block text-xs text-ink-3">{copy.in_progress}</span>}
                </div>
                {locked ? (
                    <span className="inline-flex items-center gap-1.5 text-xs font-medium text-ink-3">
                        <Icon name="lock" size={14} />{copy.locked}
                    </span>
                ) : (
                    <Link href={`/session/${lesson.lessonId}`} aria-label={`${action} · ${lesson.title}`}
                        className={`inline-flex min-h-11 items-center gap-2 rounded-xl px-4 text-sm font-semibold transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ink motion-reduce:transition-none ${done ? "bg-surface-3 text-ink hover:bg-bg-2" : "bg-primary text-on-primary hover:bg-primary-strong"}`}>
                        {action}<Icon name="arrow-right" size={15} />
                    </Link>
                )}
            </div>
        </li>
    );
}

export function SkillLessons({ skill, stage, copy }: { skill: SkillTreeNode; stage: string; copy: PathCopy }) {
    const { data, isLoading, isLoadingError, refetch } = useLessonsForSkill(skill.slug);
    const lessons = [...(data ?? [])].sort((a, b) => a.topicOrder - b.topicOrder || a.orderInTopic - b.orderInTopic);
    const completed = lessons.filter((lesson) => lesson.status === "completed");
    const count = data ? lessons.length : skill.totalLessonCount;
    const done = data ? completed.length : skill.completedLessonCount;
    const pct = count > 0 ? Math.round(done / count * 100) : 0;
    const accuracy = completed.length ? Math.round(completed.reduce((sum, l) => sum + l.bestScore, 0) / completed.length) : null;
    const next = lessons.find((l) => l.status === "in_progress" || l.status === "available");
    const list = useRef<HTMLOListElement>(null);
    const [nextOffscreen, setNextOffscreen] = useState(false);

    useEffect(() => {
        const target = list.current?.querySelector<HTMLElement>('[data-next]');
        if (!target) return;
        if (target.previousElementSibling && target.getBoundingClientRect().top > window.innerHeight) {
            target.scrollIntoView({ block: "center" });
        }
        const observer = new IntersectionObserver(([entry]) => setNextOffscreen(!entry.isIntersecting));
        observer.observe(target);
        return () => observer.disconnect();
    }, [next?.lessonId]);

    return (
        <section className="min-w-0">
            <header className="relative isolate overflow-hidden rounded-[24px] bg-path-forest text-white sm:rounded-[30px]">
                <div aria-hidden="true" data-skill={skill.slug} className="path-cover-art absolute inset-y-0 right-0 -z-1 w-[55%] bg-cover bg-center" />
                <div className="relative flex min-h-[212px] flex-col items-start justify-between gap-6 p-6 sm:min-h-[255px] sm:px-9 sm:py-8 xl:min-h-[278px] xl:px-10">
                    <span className="inline-flex max-w-[75%] items-center gap-2 text-xs font-semibold tracking-wide text-white/85">
                        <span className="size-2 shrink-0 rounded-full bg-primary" />{stage}
                    </span>
                    <h2 className="max-w-[72%] text-[clamp(2.15rem,4.1vw,4.25rem)] leading-[1.02] font-bold tracking-[-.045em] text-balance [overflow-wrap:anywhere] sm:max-w-[62%]">{skill.title}</h2>
                    <div className="w-[46%] max-w-72 sm:w-[56%]">
                        <div className="mb-2 flex items-baseline justify-between gap-2 text-xs font-semibold">
                            <span className="text-white/80">{copy.progress}</span><span>{pct}%</span>
                        </div>
                        <progress aria-label={copy.progress} className="path-cover-progress block h-1.5 w-full overflow-hidden rounded-full" max="100" value={pct} />
                    </div>
                </div>
            </header>

            {isLoadingError ? (
                <ErrorState title={copy.lessonError} message={copy.retryHint} retryLabel={copy.retry} onRetry={() => refetch()} />
            ) : isLoading ? (
                <p role="status" className="py-10 text-center text-ink-3">{copy.loading}</p>
            ) : (
                <>
                    <div className="mt-7 mb-4 flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1 sm:mt-9 sm:mb-5">
                        <h2 className="text-[25px] font-semibold tracking-[-.035em] text-ink-heading sm:text-[30px]">{copy.lessons}</h2>
                        <p className="text-sm text-ink-3">{copy.complete} <strong className="font-semibold text-ink-2">{done} / {count}</strong></p>
                    </div>
                    {count > 0 ? (
                        <ol ref={list} className="relative m-0 grid list-none gap-2.5 p-0 before:absolute before:top-8 before:bottom-8 before:left-3.5 before:border-l before:border-line-strong sm:before:left-[18px]">
                            {lessons.map((lesson, index) => <LessonRow key={lesson.lessonId} lesson={lesson} index={index} next={next?.lessonId === lesson.lessonId} copy={copy} />)}
                        </ol>
                    ) : <p className="rounded-2xl border border-dashed border-line-strong px-5 py-8 text-center text-ink-3">{copy.noLessons}</p>}
                    {count > 0 && <div className="mt-4 flex flex-wrap gap-x-5 gap-y-1 ps-10 text-xs text-ink-3 sm:ps-13">
                        <span>{copy.remaining} · {count - done}</span>
                        {accuracy !== null && <span>{copy.accuracy} · {accuracy}%</span>}
                    </div>}
                </>
            )}
            {next && nextOffscreen && (
                <Link href={`/session/${next.lessonId}`} aria-label={`${copy.next} · ${next.title}`}
                    className="fixed right-4 bottom-[calc(82px+env(safe-area-inset-bottom))] z-30 inline-flex max-w-[calc(100%-2rem)] items-center gap-3 rounded-full bg-path-forest px-5 py-3 text-sm font-bold text-white shadow-lg focus-visible:outline-2 focus-visible:outline-primary md:right-8 md:bottom-6">
                    <Icon name="play" size={15} className="shrink-0 text-primary" /><span className="truncate">{next.title}</span><Icon name="arrow-right" size={15} className="shrink-0" />
                </Link>
            )}
        </section>
    );
}
