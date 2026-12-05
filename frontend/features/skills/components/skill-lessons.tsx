"use client";

import Link from "next/link";
import { PathNavigation } from "./path-navigation";
import { SkillCover } from "./skill-cover";
import { useEffect, useRef, useState } from "react";
import type { LessonSummary } from "@/features/exercise/hooks/use-lesson";
import { pathHref, type PathBlock } from "../path-blocks";
import type { PathCopy } from "@/features/skills/constants/path-copy";
import { Icon } from "@/shared/components/icon";

function lessonHref(id: string, exitPath?: string) {
    return exitPath ? `/session/${id}?${new URLSearchParams({ exit: exitPath })}` : `/session/${id}`;
}

function LessonRow({ lesson, index, next, copy, exitPath }: {
    lesson: LessonSummary; index: number; next: boolean; copy: PathCopy; exitPath?: string;
}) {
    const locked = lesson.status === "locked";
    const done = lesson.status === "completed";
    const action = done ? copy.repeat : lesson.status === "in_progress" ? copy.resume : copy.start;

    const frame = locked
        ? "rounded-2xl border border-path-locked-border bg-path-locked"
        : next ? "rounded-2xl border border-line-strong bg-surface" : "border-b border-line-strong";

    return (
        <li data-next={next || undefined} className="min-w-0 before:ms-5 before:block before:h-3 before:w-px before:bg-ink-4/50 first:before:hidden sm:before:ms-6">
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
                    <Link href={lessonHref(lesson.lessonId, exitPath)} aria-label={`${action} · ${lesson.title}`}
                        className={`inline-flex min-h-11 items-center gap-2 rounded-xl px-4 text-sm font-semibold transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ink motion-reduce:transition-none ${done ? "bg-surface-3 text-ink hover:bg-bg-2" : "bg-primary text-on-primary hover:bg-primary-strong"}`}>
                        {action}<Icon name="arrow-right" size={15} />
                    </Link>
                )}
            </div>
        </li>
    );
}

interface SkillLessonsProps {
    skillSlug: string;
    block: PathBlock;
    blocks: PathBlock[];
    copy: PathCopy;
}

export function SkillLessons({ skillSlug, block, blocks, copy }: SkillLessonsProps) {
    const lessons = [...(block.lessons ?? [])].sort((a, b) => a.orderInTopic - b.orderInTopic);
    const completed = lessons.filter(lesson => lesson.status === "completed");
    const count = lessons.length;
    const done = completed.length;
    const pct = count > 0 ? Math.round(done / count * 100) : 0;
    const accuracy = done ? Math.round(completed.reduce((sum, lesson) => sum + lesson.bestScore, 0) / done) : null;
    const exitPath = pathHref(skillSlug, block);
    const next = lessons.find((l) => l.status === "in_progress" || l.status === "available");
    const list = useRef<HTMLOListElement>(null);
    const [nextOffscreen, setNextOffscreen] = useState(false);

    useEffect(() => {
        const target = list.current?.querySelector<HTMLElement>('[data-next]');
        if (!target) return;
        const observer = new IntersectionObserver(([entry]) => setNextOffscreen(!entry.isIntersecting));
        observer.observe(target);
        return () => observer.disconnect();
    }, [next?.lessonId]);

    return (
        <section className="min-w-0">
            <PathNavigation skillSlug={skillSlug} blocks={blocks} selected={block} copy={copy} />
            <SkillCover blockNumber={block.number} title={block.title} stage={`${copy.block} ${block.number} / ${blocks.length}`} progress={pct} progressLabel={copy.progress} heading="h2" />
            <div className="mt-7 mb-4 flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1 sm:mt-9 sm:mb-5">
                <h2 className="text-[25px] font-semibold tracking-[-.035em] text-ink-heading sm:text-[30px]">{copy.blockLessons}</h2>
                <p className="text-sm text-ink-3">{copy.complete} <strong className="font-semibold text-ink-2">{done} / {count}</strong></p>
            </div>
            {count > 0 ? (
                <ol ref={list} aria-label={block.title} className="path-lessons-enter m-0 list-none p-0">
                    {lessons.map((lesson, index) =>
                        <LessonRow key={lesson.lessonId} lesson={lesson} index={index} next={next?.lessonId === lesson.lessonId} copy={copy} exitPath={exitPath} />
                    )}
                </ol>
            ) : <p className="rounded-2xl border border-dashed border-line-strong px-5 py-8 text-center text-ink-3">{copy.noLessons}</p>}
            {accuracy !== null && <p className="mt-4 text-xs text-ink-3">{copy.accuracy} · {accuracy}%</p>}
            {next && nextOffscreen && (
                <Link href={lessonHref(next.lessonId, exitPath)} aria-label={`${copy.next} · ${next.title}`}
                    className="fixed right-4 bottom-[calc(82px+env(safe-area-inset-bottom))] z-30 inline-flex max-w-[calc(100%-2rem)] items-center gap-3 rounded-full bg-path-forest px-5 py-3 text-sm font-bold text-white shadow-lg focus-visible:outline-2 focus-visible:outline-primary md:right-8 md:bottom-6">
                    <Icon name="play" size={15} className="shrink-0 text-primary" /><span className="truncate">{next.title}</span><Icon name="arrow-right" size={15} className="shrink-0" />
                </Link>
            )}
        </section>
    );
}
