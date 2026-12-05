"use client";

import { courseBlockTitle, courseName } from "@/features/skills/constants/course";
import { useEffect, useRef, type ReactNode } from "react";
import { useGuidebookCopy } from "@/features/skills/constants/guidebook-copy";
import { Icon, type IconName } from "@/shared/components/icon";
import { LessonHomeButton } from "@/features/exercise/components/lesson-home-button";
import { Wordmark } from "@/shared/components/wordmark";
import { useEnterAction } from "@/features/exercise/hooks/use-enter-action";
import type { ExerciseData } from "@/features/exercise/hooks/use-lesson";
import { isLessonPractice } from "@/features/exercise/components/lesson-practice";
import { CoverArtwork } from "@/features/skills/components/skill-cover";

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
    ru: { path: courseName.ru, studio: "Тренажёр разговоров", block: "Блок", lesson: "Урок", outline: "В этом уроке", step: "Шаг", of: "из", review: "Работа над ошибками", done: "Урок пройден", result: "Результат", stages: ["Разберём идею", "Пример разговора", "Проверка знаний", "Твой ответ клиенту"] },
    en: { path: courseName.en, studio: "Conversation studio", block: "Block", lesson: "Lesson", outline: "In this lesson", step: "Step", of: "of", review: "Review", done: "Lesson complete", result: "Result", stages: ["The idea", "Example conversation", "Knowledge check", "Your reply to the customer"] },
};
const stageIcons: IconName[] = ["book", "message", "layers", "mic"];
export type StudioPhase = "lesson" | "review" | "result";

export function ConversationStudio({ techniquePractice = false, lesson, english, onExit, onGoHome, step, total, phase = "lesson", focusKey, children }: {
    techniquePractice?: boolean; lesson: StudioLesson; english: boolean; onExit: () => void; onGoHome: () => void; step: number; total: number;
    phase?: StudioPhase; focusKey: string; children: ReactNode;
}) {
    const guidebook = useGuidebookCopy();
    const t = labels[english ? "en" : "ru"];
    const knowledgeCheck = 2;
    const finalPractice = 3;
    const stage = phase === "review" ? knowledgeCheck
        : step === total - 1 ? finalPractice : techniquePractice ? knowledgeCheck : Math.min(step, knowledgeCheck);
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
    const progressLabel = finished ? (techniquePractice ? guidebook.practiceComplete : t.done) : `${t.step} ${step + 1} ${t.of} ${total}`;
    return <main className="conversation-studio min-h-(--screen-height) bg-bg text-ink" lang={english ? "en" : "ru"}>
        <header className="studio-header mx-auto flex items-center justify-between gap-4">
            <div className="flex min-w-0 items-center gap-5">
                {finished ? <button type="button" aria-label={guidebook.lessonHome} className="min-h-11 cursor-pointer rounded-lg focus-visible:outline-2 focus-visible:outline-primary" onClick={onGoHome}><Wordmark size={28} /></button> : <LessonHomeButton onGoHome={onGoHome} />}
                <span className="studio-divider hidden h-5 w-px bg-line sm:block" />
                <span className="hidden text-sm font-semibold text-ink-3 sm:block">{t.studio}</span>
            </div>
            <button className="studio-back inline-flex items-center gap-2" onClick={onExit}><Icon name="arrow-left" size={16}/>{techniquePractice ? guidebook.backToTechnique : t.path}</button>
        </header>
        <div className="studio-spread mx-auto grid items-start">
            <aside className="studio-index min-w-0">
                <div className="relative isolate flex min-h-30 flex-col justify-between gap-3 overflow-hidden rounded-[17px] bg-path-forest px-5 py-4 text-white min-[761px]:min-h-64 min-[761px]:gap-14 min-[761px]:rounded-[24px] min-[761px]:p-[clamp(24px,2.4vw,36px)]">
                    <CoverArtwork blockNumber={block} className="w-[60%] min-[761px]:w-[85%]" />
                    <p className="studio-coordinate">
                        <span className="studio-led" />{t.block} {String(block).padStart(2, "0")}
                        <span aria-hidden="true">/</span>{t.lesson} {String(lesson.lesson_number).padStart(2, "0")}
                    </p>
                    <h2 className="studio-cover-title">{courseBlockTitle(lesson.block_title, english)}</h2>
                </div>
                <div className="studio-outline">
                    <p className="studio-label">{t.outline}</p>
                    <ol>{t.stages.map((name, i) => {
                        if (techniquePractice && i < knowledgeCheck) return null;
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

export function StudioResult({ techniquePractice = false, english, review = false, accuracy, duration, returnLabel, onAction }: {
    techniquePractice?: boolean; english: boolean; review?: boolean; accuracy: number; duration: number; returnLabel?: string; onAction: () => void;
}) {
    const guidebook = useGuidebookCopy();
    useEnterAction(onAction);
    const time = new Intl.NumberFormat(english ? "en" : "ru", { minimumIntegerDigits: 2 }).format(duration % 60);
    return <div className="studio-end">
        <span className="studio-end-icon"><Icon name={review ? "target" : "check"} size={32}/></span>
        <h1 className="theory-card-title">{review ? (english ? "Revisit your answers" : "Вернёмся к сложным заданиям") : techniquePractice ? guidebook.practiceComplete : (english ? "Lesson complete" : "Урок пройден")}</h1>
        {!review && <dl className="studio-stats">
            <div><dt>{english ? "First-pass accuracy" : "Точность с первой попытки"}</dt><dd>{accuracy}%</dd></div>
            <div><dt>{english ? "Time in lesson" : "Время в уроке"}</dt><dd>{Math.floor(duration / 60)}:{time}</dd></div>
        </dl>}
        <button className="btn btn-primary btn-lg" onClick={onAction}>{review ? (english ? "Review mistakes" : "Разобрать ошибки") : returnLabel ?? (techniquePractice ? guidebook.backToTechnique : (english ? "Back to learning path" : "Вернуться к пути"))} <Icon name="arrow-right" size={18}/></button>
    </div>;
}
