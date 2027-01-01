import { useEffect, useRef, useState } from "react";
import { Icon } from "@/shared/components/icon";
import { Modal } from "@/shared/components/modal";
import type { Exchange, Review } from "../domain";
import { scoreOf } from "../conversation";
import { trainingTarget } from "../metrics";
import { useCheckpoint, useSession } from "../session";
import { ask, type Draft, type Line } from "../training";
import { useMicrophone, useSpeaker } from "../voice";
import { Back } from "./common";
import { Contact } from "./portrait";
import { AnswerField, SoundWave } from "./reply";

function Duration({ started }: { started?: number }) {
    const [now, update] = useState(() => Date.now());
    useEffect(() => {
        if (!started) return;
        const timer = window.setInterval(() => update(Date.now()), 1000);
        return () => window.clearInterval(timer);
    }, [started]);
    const seconds = started ? Math.max(0, Math.floor((now - started) / 1000)) : 0;
    return <span className="tabular-nums">
        {String(Math.floor(seconds / 60)).padStart(2, "0")}:{String(seconds % 60).padStart(2, "0")}
    </span>;
}

export function Transcript({ turns, line, name, thinking, error }: {
    turns: Exchange[]; line?: string; name: string; thinking?: boolean; error?: string;
}) {
    const log = useRef<HTMLDivElement>(null);
    useEffect(() => {
        if (log.current) log.current.scrollTop = log.current.scrollHeight;
    }, [turns, line, thinking, error]);
    return <div ref={log} className="dialog-log" role="log" aria-label="Переписка">
        {turns.map((turn, index) => <div key={index} className="dialog-pair">
            <p><span className="sr-only">{name}. </span>{turn.client}</p>
            <p className="outgoing"><span className="sr-only">Вы. </span>{turn.reply}</p>
        </div>)}
        {line && <p><span className="sr-only">{name}. </span>{line}</p>}
        {thinking && <p className="writing">{name} печатает<span aria-hidden="true">…</span></p>}
    </div>;
}

function AudioIcon({ mute }: { mute: boolean }) {
    return <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" width={21} height={21} aria-hidden="true">
        <path d="M3 9h4l5-4v14l-5-4H3z"/>
        {mute ? <path d="m16 10 5 5m0-5-5 5"/> : <path d="M16 8a6 6 0 0 1 0 8m3-11a10 10 0 0 1 0 14"/>}
    </svg>;
}

export function TrainingDialog({ index, voice }: { index: number; voice: boolean }) {
    const { workspace, actor, go, record } = useSession();
    const { company } = workspace;
    const target = trainingTarget(workspace, { kind: "call", index }, actor.id);
    const industry = company.id;
    const channel = voice ? "voice" : "chat";
    const scenario = company.scenarios[index];
    const [name, position] = scenario.partner.split(" · ");
    const [draft, change, clear] = useCheckpoint<Draft>(`call/${index}`, { turns: [], text: "" });
    const pendingChannel = useRef(channel);
    const [retry, retryNow] = useState(0);
    const [error, fail] = useState("");
    const [muted, mute] = useState(false);
    const [typing, type] = useState(!!draft.text);
    const [panel, show] = useState<"dialog" | "hints" | null>(null);
    const [reviewing, setReviewing] = useState(false);
    const [reviewError, setReviewError] = useState("");
    const reviewRequest = useRef<AbortController | null>(null);
    const { turns, line, text, started } = draft;
    const speaker = useSpeaker(industry, index, line, voice && !muted);
    const waiting = !line && !error;
    const blocked = !line || line.ended || reviewing;

    // A missing line denotes an unanswered turn, including the opening contact.
    // The full dialogue is scoped to the actor. Remounting resumes that turn.
    useEffect(() => {
        if (line) return;
        const request = new AbortController();
        const signal = request.signal;
        const start = window.setTimeout(async () => {
            try {
                const answer = await ask<Line>("dialog", { industry, index, channel: pendingChannel.current, turns }, signal);
                if (signal.aborted) return;
                fail("");
                const at = Date.now();
                change(prev => ({ ...prev, line: answer, started: prev.started ?? at }));
            } catch (reason) {
                if (!signal.aborted) fail((reason as Error).message);
            }
        }, 20);
        return () => { window.clearTimeout(start); request.abort(); };
    }, [industry, index, turns, line, retry, change]);

    useEffect(() => () => reviewRequest.current?.abort(), []);

    function submit(reply: string) {
        if (blocked || !reply.trim() || !line) return;
        speaker.silence();
        type(false);
        setReviewError("");
        pendingChannel.current = channel;
        change(prev => ({
            turns: [...prev.turns, { client: line.text, reply: reply.trim() }],
            text: "", started: prev.started,
        }));
    }

    const mic = useMicrophone(industry, submit);

    function cancelAudio() {
        mic.cancel();
        speaker.silence();
    }
    function switchMode() {
        cancelAudio();
        type(!!draft.text);
        go({ page: "practice", activity: { kind: "call", index }, voice: !voice });
    }
    function leave() {
        cancelAudio();
        go({ page: "practice" });
    }
    async function finish() {
        if (!turns.length) {
            if (!text.trim()) clear();
            leave();
            return;
        }
        if (reviewing || waiting) return;
        cancelAudio();
        setReviewing(true);
        setReviewError("");
        const request = new AbortController();
        reviewRequest.current = request;
        try {
            const review = await ask<Review>("review", { industry, index, channel, turns, lastLine: line?.text }, request.signal);
            if (request.signal.aborted) return;
            const attempt = record({
                kind: "call", index, channel, dialog: turns, lastLine: line?.text, review, score: scoreOf(review),
            });
            clear();
            go({ page: "reviews", review: attempt });
        } catch (reason) {
            if (!request.signal.aborted) {
                setReviewing(false);
                setReviewError((reason as Error).message);
            }
        }
    }

    const send = <AnswerField text={text} change={value => change(prev => ({ ...prev, text: value }))} send={submit}
        disabled={blocked || mic.active} focus/>;
    const controls = <div className="flex flex-wrap gap-2">
        <button className="demo-control" disabled={reviewing} onClick={switchMode}>
            <Icon name={voice ? "message" : "phone"} size={16}/>{voice ? "В чат" : "Позвонить"}
        </button>
        <button className="demo-control" onClick={() => show("hints")}><Icon name="lightbulb" size={16}/>Задача</button>
    </div>;
    const hints = <div className="space-y-4 text-sm">
        <div><h2 className="demo-title mb-2">{scenario.title}</h2><p>{scenario.situation}</p></div>
        <div><h3 className="mb-1 font-bold">Ваша цель</h3><p>{scenario.goal}</p></div>
        <details className="border-t border-line pt-3">
            <summary className="font-bold">Критерии оценки · от {target}%</summary>
            <ol className="mt-2 list-decimal space-y-1.5 pl-5 text-ink-secondary">
                {scenario.turns.flatMap(s => s.checks).map(check => <li key={check}>{check}</li>)}
            </ol>
        </details>
        <p className="demo-note">Отвечайте своими словами. Завершите диалог, когда договоритесь о следующем шаге.</p>
    </div>;
    const failure = (error || reviewError) && <div role="alert" className="training-error">
        <p>{error || reviewError} Ход разговора сохранён.</p>
        <button className="demo-control" onClick={() => {
            if (reviewError) void finish();
            else { pendingChannel.current = channel; fail(""); retryNow(n => n + 1); }
        }}>{reviewError ? "Повторить разбор" : "Повторить запрос"}</button>
    </div>;
    const status = reviewing ? "Разбираем разговор" : waiting ? turns.length ? "Собеседник обдумывает ответ" : "Идёт вызов…"
        : error ? "Связь прервалась" : mic.stage === "request" ? "Запрашиваем микрофон"
        : mic.stage === "listening" ? "Вы говорите" : mic.stage === "recognizing" ? "Распознаём речь"
        : speaker.stage === "synthesizing" && !muted ? "Готовим звук"
        : speaker.stage === "playing" && !muted ? `Говорит ${name}` : line?.ended ? "Разговор закончен" : "Ваша очередь";
    const reviewAction = <button className="demo-primary" disabled={reviewing || waiting || mic.active || !turns.length}
        onClick={() => void finish()}>{reviewing ? "Анализируем…" : line?.ended ? "Получить разбор" : "Завершить"}</button>;

    return <section className="practice-room">
        <div className="room-header">
            <Back onClick={leave}>К практике</Back>
            {controls}
        </div>
        {voice ? <div className="call-stage">
            <div className="call-header">
                <span><i/><Duration started={started}/></span>
                <span>{scenario.title}</span>
                <button onClick={() => show("dialog")}><Icon name="message" size={16}/>Диалог</button>
            </div>
            <div className="call-main">
                <div className={`call-portrait ${speaker.stage === "playing" && !muted ? "speaking" : ""}`}>
                    <Contact company={industry} index={index} size={160}/>
                </div>
                <h1>{name}</h1>
                <p className="call-role">{position}</p>
                <SoundWave scope={mic.scope ?? speaker.scope}/>
                <div role="status" className="call-status">{status}</div>
                {failure}
                {line && <div className="call-subtitles">
                    <p>{mic.interim || line.text}</p>
                    {!mic.active && !reviewing && !muted && <button className="listen-again" onClick={speaker.stage === "playing" ? speaker.silence : speaker.play}
                        disabled={speaker.stage === "synthesizing"}>{speaker.stage === "playing" ? "Остановить звук" : "Повторить"}</button>}
                </div>}
                {(speaker.error || mic.error) && <p role="alert" className="call-warning">{mic.error || speaker.error}</p>}
            </div>
            <div className="call-footer">
                {typing && !line?.ended && send}
                <div className="call-actions">
                    <button className="call-side" aria-pressed={muted} aria-label={muted ? "Включить звук" : "Выключить звук"}
                        onClick={() => { speaker.silence(); mute(!muted); }}>
                        <AudioIcon mute={muted}/><span>Звук</span>
                    </button>
                    <button className={`call-micro ${mic.active ? "recording" : ""}`}
                        aria-label={mic.stage === "listening" ? "Отправить голосовой ответ" : mic.active ? "Отменить запись" : "Включить микрофон"}
                        disabled={blocked || !!text.trim()} onClick={() => {
                            if (mic.stage === "listening") mic.stop();
                            else if (mic.active) mic.cancel();
                            else { speaker.silence(); type(false); void mic.start(); }
                        }}>
                        <Icon name={mic.stage === "listening" ? "send" : mic.active ? "close" : "mic"} size={25}/>
                        <span>{mic.stage === "listening" ? "Ответить" : mic.active ? "Отмена" : "Микрофон"}</span>
                    </button>
                    <button className="call-hang" aria-label={turns.length ? "Завершить звонок" : "Отменить звонок"}
                        disabled={reviewing || (waiting && turns.length > 0) || mic.active} onClick={() => void finish()}>
                        <Icon name="phone" size={25}/><span>{reviewing ? "Разбор…" : "Завершить"}</span>
                    </button>
                    <button className="call-side" aria-pressed={typing} disabled={mic.active || reviewing || line?.ended} onClick={() => type(!typing)}>
                        <Icon name="edit" size={20}/><span>Текст</span>
                    </button>
                </div>
                <div className="call-notice">{mic.active ? <button onClick={mic.cancel}>Отменить запись</button>
                    : line?.ended ? "Завершите звонок, чтобы получить разбор."
                    : text.trim() && !typing ? <button onClick={() => type(true)}>Вернуться к черновику ответа</button>
                    : text.trim() ? "Чтобы включить микрофон, отправьте или очистите черновик."
                    : "Нажмите на микрофон и скажите реплику. Распознанный текст отправится собеседнику."}</div>
            </div>
        </div> : <div className="messenger">
            <div className="chat-panel demo-panel">
                <div className="chat-header">
                    <Contact company={industry} index={index} size={47}/>
                    <div className="min-w-0 flex-1">
                        <h1 className="demo-title">{name}</h1><p className="demo-note mt-1 capitalize">{position}</p>
                    </div>
                    {reviewAction}
                </div>
                <Transcript turns={turns} line={line?.text} thinking={waiting} name={name} error={error}/>
                {reviewing && <p role="status" className="review-wait">Сверяем ответы с шестью критериями…</p>}
                {failure}
                {!line?.ended ? send : <p className="demo-note p-3 text-center">Собеседник попрощался. Можно получить разбор.</p>}
            </div>
            <aside className="demo-panel chat-brief">{hints}</aside>
        </div>}
        <p className="ai-disclosure">Диалог и разбор ведёт Codex Astra. {voice && "Звук обрабатывают сервис распознавания речи и Fish Audio. "}Используйте только вымышленные данные.</p>
        {panel && <Modal open onClose={() => show(null)} title={panel === "hints" ? "Задача тренировки" : "Диалог"}>
            {panel === "hints" ? hints : <Transcript turns={turns} line={line?.text} name={name}/>}
        </Modal>}
    </section>;
}
