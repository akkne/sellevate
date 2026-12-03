"use client";

import { useEffect, useRef, useState } from "react";
import { useVoiceMemoRecorder } from "@/features/companies/hooks/use-voice-memo-recorder";
import { useSubmitExercise, type ExerciseData } from "@/features/exercise/hooks/use-lesson";
import { Icon } from "@/shared/components/icon";
import { useAuthStore } from "@/shared/stores/auth-store";
import "./lesson-practice.css";

interface PracticeContent {
    practice_mode: "voice_or_text";
    situation?: string;
    instruction: string;
    evaluation_criteria?: string[];
}

export function isLessonPractice(exercise?: ExerciseData): exercise is ExerciseData & { content: PracticeContent } {
    if (exercise?.type !== "free_text") return false;
    const content = exercise.content;
    return typeof content === "object" && content !== null
        && "practice_mode" in content && content.practice_mode === "voice_or_text";
}

const practiceCopy = {
    ru: {
        customer: "Покупатель", required: "Обязательно", criteria: "На что обратить внимание", voice: "Голосом", text: "Текстом", mode: "Способ ответа",
        start: "Начать запись", stop: "Остановить запись", recording: "Идёт запись", listening: "Распознаём речь…",
        access: "Разрешите доступ к микрофону", unavailable: "Запись недоступна. Можно ответить текстом.",
        fail: "Записать или распознать речь не удалось. Попробуйте ещё раз или ответьте текстом.",
        edit: "После записи можно поправить текст.", label: "Твой ответ", submit: "Отправить ответ", grading: "Проверяем ответ…",
        error: "Не удалось проверить ответ. Текст сохранён, попробуйте ещё раз.", feedback: "Разбор ответа",
        retry: "Попробовать ещё", finish: "Завершить урок", score: "Оценка",
    },
    en: {
        customer: "Customer", required: "Required", criteria: "What to focus on", voice: "Voice", text: "Text", mode: "Answer format",
        start: "Start recording", stop: "Stop recording", recording: "Recording", listening: "Transcribing…",
        access: "Allow microphone access", unavailable: "Recording is unavailable. You can type your answer.",
        fail: "Recording or transcription failed. Try again or type your answer.",
        edit: "You can edit the transcript before sending.", label: "Your answer", submit: "Submit answer", grading: "Reviewing your answer…",
        error: "We couldn’t review your answer. Your draft is saved. Try again.", feedback: "Your feedback",
        retry: "Try again", finish: "Finish lesson", score: "Score",
    },
};

type PracticeCopy = typeof practiceCopy.ru;

function VoiceInput({ copy, onTranscript, onBusy }: { copy: PracticeCopy; onTranscript: (text: string) => void; onBusy: (value: boolean) => void }) {
    const [empty, setEmpty] = useState(false);
    const recorder = useVoiceMemoRecorder({ onTranscript: (fragment) => {
        if (fragment.trim()) onTranscript(fragment.trim());
        else setEmpty(true);
    } });
    const busy = recorder.state === "requesting-permission" || recorder.state === "recording" || recorder.state === "transcribing";
    useEffect(() => { onBusy(busy); }, [busy, recorder.state, onBusy]);

    return <div className="lesson-practice-voice">
        {recorder.isSupported ? <>
            <button type="button" className="lesson-practice-record" disabled={recorder.state === "requesting-permission" || recorder.state === "transcribing"}
                onClick={() => {
                    setEmpty(false);
                    if (recorder.state === "recording") recorder.stopRecording();
                    else { onBusy(true); void recorder.startRecording(); }
                }}>
                <Icon name="mic" size={17} />{recorder.state === "recording" ? copy.stop : copy.start}
            </button>
            <span role="status">{recorder.state === "requesting-permission" ? copy.access
                : recorder.state === "recording" ? copy.recording : recorder.state === "transcribing" ? copy.listening : copy.edit}</span>
            {(recorder.state === "error" || empty) && <p role="alert">{copy.fail}</p>}
        </> : <p role="status">{copy.unavailable}</p>}
    </div>;
}

function getDraft(key: string | null) {
    try { return key ? sessionStorage.getItem(key) ?? "" : ""; } catch { return ""; }
}

function saveDraft(key: string | null, text: string) {
    if (!key) return;
    try {
        if (text) sessionStorage.setItem(key, text);
        else sessionStorage.removeItem(key);
    } catch { /* The field remains usable when browser storage is disabled. */ }
}

function practiceDraftKey(userId: string, exerciseId: string) {
    return `lesson-practice:${userId}:${exerciseId}`;
}

export function clearPracticeDraft(userId: string, exerciseId: string) {
    const key = practiceDraftKey(userId, exerciseId);
    saveDraft(key, "");
    saveDraft(key + ":feedback", "");
}

interface PracticeReview {
    firstPassed: boolean;
    result: { score: number; feedback: string } | null;
}

function getReview(key: string | null): PracticeReview | null {
    try {
        const value = JSON.parse(getDraft(key));
        if (!value || typeof value.firstPassed !== "boolean") return null;
        if (value.result === null) return { firstPassed: value.firstPassed, result: null };
        if (!Number.isFinite(value.result?.score) || typeof value.result.feedback !== "string") return null;
        return { firstPassed: value.firstPassed, result: { score: value.result.score, feedback: value.result.feedback } };
    } catch { return null; }
}

export function LessonPractice({ exercise, english, onComplete }: {
    exercise: ExerciseData & { content: PracticeContent };
    english: boolean;
    onComplete: (firstPassed: boolean) => void;
}) {
    const copy = english ? practiceCopy.en : practiceCopy.ru;
    const userId = useAuthStore(state => state.authenticatedUser?.id);
    const draftKey = userId ? practiceDraftKey(userId, exercise.exerciseId) : null;
    const [text, setText] = useState(() => getDraft(draftKey));
    const [mode, setMode] = useState<"voice" | "text">("text");
    const [recording, setRecording] = useState(false);
    const feedbackKey = draftKey ? draftKey + ":feedback" : null;
    const [review, setReview] = useState(() => getReview(feedbackKey));
    const input = useRef<HTMLTextAreaElement>(null);
    const submitLock = useRef(false);
    const submit = useSubmitExercise();
    const result = review?.result;
    function saveReview(next: PracticeReview) {
        setReview(next);
        saveDraft(feedbackKey, JSON.stringify(next));
    }
    function update(value: string) {
        setText(value);
        saveDraft(draftKey, value);
    }
    function send() {
        const answer = text.trim();
        if (!answer || recording || submitLock.current || result) return;
        submitLock.current = true;
        submit.mutate({ exerciseId: exercise.exerciseId, answer: { text: answer } }, {
            onSuccess: scored => {
                saveReview({
                    firstPassed: review?.firstPassed ?? (scored.isCorrect || scored.score >= 70),
                    result: { score: scored.score, feedback: scored.aiFeedback ?? scored.explanation ?? "" },
                });
            },
            onSettled: () => { submitLock.current = false; },
        });
    }
    // Imported bundles also serve plain-text readers and repeat the format choice in the brief.
    const instruction = exercise.content.instruction.replace(/\s*Ответь голосом или текстом\.\s*$/u, "").trim();
    return <section className="lesson-practice-panel">
        {exercise.content.situation && <div className="lesson-practice-customer">
            <p className="lesson-practice-speaker"><Icon name="message" size={16} />{copy.customer}</p>
            <blockquote>{exercise.content.situation}</blockquote>
        </div>}
        {instruction && <p className="lesson-practice-instruction">{instruction}</p>}
        {!!exercise.content.evaluation_criteria?.length && <details className="lesson-practice-criteria">
            <summary>{copy.criteria}</summary><ul>{exercise.content.evaluation_criteria.map(c => <li key={c}>{c}</li>)}</ul>
        </details>}
        {result ? <div className="lesson-practice-feedback" aria-live="polite">
            <p className="lesson-practice-feedback-title">{copy.feedback}</p>
            <p><strong>{copy.score} · {result.score}/100</strong></p>
            {result.feedback && <p>{result.feedback}</p>}
            <blockquote>{text}</blockquote>
            <div className="lesson-practice-actions"><button type="button" className="lesson-practice-secondary" onClick={() => {
                saveReview({ firstPassed: review.firstPassed, result: null });
                submit.reset(); setMode("text");
            }}>{copy.retry}</button>
            <button type="button" className="lesson-practice-submit" onClick={() => {
                saveDraft(draftKey, ""); saveDraft(feedbackKey, ""); onComplete(review.firstPassed);
            }}>{copy.finish}<Icon name="arrow-right" size={16} /></button></div>
        </div> : <form className="lesson-practice-form" onSubmit={event => { event.preventDefault(); send(); }}>
            <fieldset className="lesson-practice-modes" disabled={submit.isPending}>
                <legend className="sr-only">{copy.mode}</legend>
                {(["voice", "text"] as const).map(option => <button key={option} type="button" aria-pressed={mode === option}
                    onClick={() => { if (mode !== option) { setMode(option); setRecording(false); } }}>
                    <Icon name={option === "voice" ? "mic" : "message"} size={16} />{copy[option]}
                </button>)}
            </fieldset>
            {mode === "voice" && !submit.isPending && <VoiceInput copy={copy} onBusy={setRecording} onTranscript={fragment => {
                update([text.trimEnd(), fragment].filter(Boolean).join(" ")); input.current?.focus();
            }} />}
            <div className="lesson-practice-field-head">
                <label className="lesson-practice-label" htmlFor="lesson-practice-answer">{copy.label}</label>
                <span>{copy.required}</span>
            </div>
            <textarea id="lesson-practice-answer" className="lesson-practice-answer" ref={input} rows={4}
                required readOnly={submit.isPending || recording} value={text} onChange={event => update(event.target.value)} />
            {submit.isError && <p role="alert" className="lesson-practice-error">{copy.error}</p>}
            <div className="lesson-practice-actions"><button className="lesson-practice-submit" disabled={!text.trim() || submit.isPending || recording}>
                {submit.isPending ? copy.grading : copy.submit}<Icon name="arrow-right" size={16} />
            </button></div>
        </form>}
    </section>;
}
