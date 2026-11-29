"use client";

import { useEffect, useRef, type ReactNode } from "react";
import { Icon, type IconName } from "@/shared/components/icon";
import { Wordmark } from "@/shared/components/wordmark";
import { useEnterAction } from "@/features/exercise/hooks/use-enter-action";
import type { ExerciseData } from "@/features/exercise/hooks/use-lesson";
import { isLessonPractice } from "@/features/exercise/components/lesson-practice";

interface StudioLesson {
    block_title: string;
    block_number: number;
    lesson_number: number;
}

export function getStudioLesson(exercises?: ExerciseData[]): StudioLesson | null {
    const last = exercises?.[exercises.length - 1];
    if (!isLessonPractice(last) || !("lesson_context" in last.content)) return null;
    const context = last.content.lesson_context;
    if (!context || typeof context !== "object") return null;
    if (!("block_title" in context) || typeof context.block_title !== "string"
        || !("block_number" in context) || typeof context.block_number !== "number"
        || !("lesson_number" in context) || typeof context.lesson_number !== "number") return null;
    return { block_title: context.block_title, block_number: context.block_number, lesson_number: context.lesson_number };
}

const labels = {
    ru: { path: "Путь обучения", studio: "Тренажёр разговоров", block: "Блок", lesson: "Урок", outline: "В этом уроке", step: "Шаг", of: "из", review: "Работа над ошибками", done: "Урок пройден", result: "Результат", stages: ["Разберём идею", "Пример разговора", "Проверка знаний", "Твой ответ клиенту"] },
    en: { path: "Learning path", studio: "Conversation studio", block: "Block", lesson: "Lesson", outline: "In this lesson", step: "Step", of: "of", review: "Review", done: "Lesson complete", result: "Result", stages: ["The idea", "Example conversation", "Knowledge check", "Your reply to the customer"] },
};
const stageIcons: IconName[] = ["book", "message", "layers", "mic"];
const covers: Record<number, string> = {
    1: "first-call-receiver", 2: "customer-questions-cover", 3: "first-call-receiver", 4: "next-step-cover",
};
export type StudioPhase = "lesson" | "review" | "result";

export function ConversationStudio({ lesson, english, onExit, step, total, phase = "lesson", focusKey, children }: {
    lesson: StudioLesson; english: boolean; onExit: () => void; step: number; total: number;
    phase?: StudioPhase; focusKey: string; children: ReactNode;
}) {
    const t = labels[english ? "en" : "ru"];
    const knowledgeCheck = 2;
    const finalPractice = 3;
    const stage = phase === "review" ? knowledgeCheck
        : step === total - 1 ? finalPractice : Math.min(step, knowledgeCheck);
    const finished = phase === "result";
    const stageLabel = finished ? t.result : phase === "review" ? t.review : t.stages[stage];
    const work = useRef<HTMLElement>(null);
    const previous = useRef(focusKey);
    useEffect(() => {
        if (previous.current === focusKey) return;
        previous.current = focusKey;
        work.current?.focus({ preventScroll: true });
        window.scrollTo({ top: 0, behavior: "instant" });
    }, [focusKey]);
    const block = lesson.block_number;
    const cover = covers[block] ?? covers[1];
    const progressLabel = finished ? t.done : `${t.step} ${step + 1} ${t.of} ${total}`;
    return <main className="conversation-studio min-h-dvh bg-bg text-ink" lang={english ? "en" : "ru"}>
        <header className="studio-header mx-auto flex items-center justify-between gap-4">
            <div className="flex min-w-0 items-center gap-5">
                <Wordmark size={28} />
                <span className="studio-divider hidden h-5 w-px bg-line sm:block" />
                <span className="hidden text-sm font-semibold text-ink-3 sm:block">{t.studio}</span>
            </div>
            <button className="studio-back inline-flex items-center gap-2" onClick={onExit}><Icon name="arrow-left" size={16}/>{t.path}</button>
        </header>
        <div className="studio-spread mx-auto grid items-start">
            <aside className="studio-index min-w-0">
                <div className="studio-cover relative isolate overflow-hidden">
                    <div className="studio-cover-lines" aria-hidden="true" />
                    <div className="studio-cover-text relative z-10">
                        <p className="studio-coordinate">
                            <span className="studio-led" />{t.block} {String(block).padStart(2, "0")}
                            <span aria-hidden="true">/</span>{t.lesson} {String(lesson.lesson_number).padStart(2, "0")}
                        </p>
                        <h2 lang="ru" className="studio-cover-title">{lesson.block_title}</h2>
                    </div>
                    <picture className={'studio-art studio-art-' + block}>
                        <source media="(max-width: 760px)" srcSet={'/' + cover + '-small.webp'}/>
                        <img alt="" src={'/' + cover + '.webp'}/>
                    </picture>
                </div>
                <div className="studio-outline">
                    <p className="studio-label">{t.outline}</p>
                    <ol>{t.stages.map((name, i) => {
                        const done = finished || i < stage;
                        const active = !finished && i === stage;
                        return <li key={name} aria-current={active ? "step" : undefined} className={active ? "is-current" : done ? "is-done" : ""}>
                            <span className="studio-node"><Icon name={done ? "check" : stageIcons[i]} size={16}/></span>{name}
                        </li>;
                    })}</ol>
                </div>
            </aside>
            <section className="studio-work min-w-0" ref={work} tabIndex={-1} aria-label={stageLabel}>
                <div className="studio-step-head flex items-center justify-between gap-4">
                    <span className="studio-stage"><Icon size={15} name={finished ? "check" : phase === "review" ? "target" : stageIcons[stage]}/>{stageLabel}</span>
                    <span className="studio-count">{progressLabel}</span>
                </div>
                <div className="studio-progress flex gap-1.5" role="progressbar" aria-label={t.lesson} aria-valuemin={0} aria-valuemax={total} aria-valuenow={finished ? total : step + 1} aria-valuetext={progressLabel}>
                    {Array.from({ length: total }, (_, i) => <span key={i} className={finished || i < step ? "done" : i === step ? "current" : ""}/>)}
                </div>
                <div className="studio-content" key={focusKey}>{children}</div>
            </section>
        </div>
    </main>;
}

export function StudioResult({ english, review = false, accuracy, duration, onAction }: {
    english: boolean; review?: boolean; accuracy: number; duration: number; onAction: () => void;
}) {
    useEnterAction(onAction);
    const time = new Intl.NumberFormat(english ? "en" : "ru", { minimumIntegerDigits: 2 }).format(duration % 60);
    return <div className="studio-end">
        <span className="studio-end-icon"><Icon name={review ? "target" : "check"} size={32}/></span>
        <h1 className="theory-card-title">{review ? (english ? "Revisit your answers" : "Вернёмся к сложным заданиям") : (english ? "Lesson complete" : "Урок пройден")}</h1>
        {!review && <dl className="studio-stats">
            <div><dt>{english ? "First-pass accuracy" : "Точность с первой попытки"}</dt><dd>{accuracy}%</dd></div>
            <div><dt>{english ? "Time in lesson" : "Время в уроке"}</dt><dd>{Math.floor(duration / 60)}:{time}</dd></div>
        </dl>}
        <button className="btn btn-primary btn-lg" onClick={onAction}>{review ? (english ? "Review mistakes" : "Разобрать ошибки") : (english ? "Back to learning path" : "Вернуться к пути")} <Icon name="arrow-right" size={18}/></button>
    </div>;
}
