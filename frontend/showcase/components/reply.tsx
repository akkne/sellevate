import { useEffect, useRef, useState } from "react";
import { Icon } from "@/shared/components/icon";
import { silence, speakLocally, transcript } from "../voice";

export function ReadAloud({ text, auto = false }: { text: string; auto?: boolean }) {
    const [message, setMessage] = useState("");
    const [playing, toggle] = useState(false);
    function play(phrase: string) {
        setMessage("");
        toggle(true);
        speakLocally(phrase, () => {
            setMessage("Локальная русская озвучка недоступна. Реплика остаётся на экране.");
            toggle(false);
        }, () => toggle(false));
    }
    useEffect(() => {
        window.speechSynthesis?.getVoices();
        const frame = auto ? window.requestAnimationFrame(() => play(text)) : null;
        return () => {
            if (frame !== null) window.cancelAnimationFrame(frame);
            silence();
        };
    }, [auto, text]);

    return <div>
        <button type="button" className="demo-link" onClick={() => {
            if (playing) { silence(); toggle(false); }
            else play(text);
        }}>
            <Icon name={playing ? "close" : "play"} size={15}/>{playing ? "Остановить" : "Прослушать"}
        </button>
        {message && <p className="demo-note" role="status">{message}</p>}
    </div>;
}

interface Recording {
    cancelled: boolean;
    stop?: () => void;
    audio?: HTMLAudioElement;
    request: AbortController;
    timer?: number;
    ticker?: number;
}

function discard(current: Recording | null) {
    if (!current) return;
    current.cancelled = true;
    current.stop?.();
    current.request.abort();
    window.clearTimeout(current.timer);
    window.clearInterval(current.ticker);
    if (current.audio) {
        current.audio.pause();
        URL.revokeObjectURL(current.audio.src);
    }
}

type Stage = "ready" | "permission" | "recording" | "processing";

export function Reply({ onSubmit, example, action = "Ответить", voice = false }: {
    onSubmit: (text: string) => void; example?: string; action?: string; voice?: boolean;
}) {
    const [draft, setDraft] = useState("");
    const [stage, setStage] = useState<Stage>("ready");
    const [clip, setClip] = useState(false);
    const [seconds, setSeconds] = useState(0);
    const [message, setMessage] = useState("");
    const [playing, setPlaying] = useState(false);
    const recording = useRef<Recording | null>(null);
    const editor = useRef<HTMLTextAreaElement>(null);
    const busy = stage !== "ready";
    useEffect(() => () => discard(recording.current), []);

    function clear() {
        discard(recording.current);
        recording.current = null;
        setPlaying(false);
        setClip(false);
        setStage("ready");
        setMessage("");
    }

    async function recognize(data: Blob, job: Recording) {
        if (job.cancelled) return;
        setStage("processing");
        try {
            job.audio = new Audio(URL.createObjectURL(data));
            job.audio.onended = () => setPlaying(false);
            setClip(true);
            const text = await transcript(data, job.request.signal);
            if (job.cancelled) return;
            if (text) {
                setDraft(value => [value.trim(), text].filter(Boolean).join(" ").slice(0, 900));
                setMessage("Проверьте расшифровку и при необходимости исправьте её.");
            } else setMessage("Речь не распознана. Попробуйте ещё раз или напишите ответ.");
        } catch (error) {
            if (!job.cancelled) setMessage(error instanceof Error && /^[А-ЯЁ]/.test(error.message) ?
                error.message : "Запись не удалось расшифровать. Введите ответ вручную.");
        } finally {
            if (!job.cancelled) setStage("ready");
        }
    }

    async function begin() {
        clear();
        silence();
        if (!navigator.mediaDevices?.getUserMedia || typeof MediaRecorder === "undefined") {
            setMessage("В этом браузере нет записи с микрофона. Введите ответ текстом.");
            return;
        }
        const job: Recording = { cancelled: false, request: new AbortController() };
        recording.current = job;
        setStage("permission");
        let stream: MediaStream | undefined;
        try {
            stream = await navigator.mediaDevices.getUserMedia({ audio: { channelCount: 1, echoCancellation: true } });
            const release = () => stream?.getTracks().forEach(track => track.stop());
            if (job.cancelled) { release(); return; }
            const recorder = new MediaRecorder(stream);
            const chunks: Blob[] = [];
            recorder.ondataavailable = event => { if (event.data.size) chunks.push(event.data); };
            recorder.onstop = () => {
                release();
                window.clearTimeout(job.timer);
                window.clearInterval(job.ticker);
                void recognize(new Blob(chunks, { type: recorder.mimeType }), job);
            };
            recorder.onerror = () => {
                if (job.cancelled) return;
                clear();
                setMessage("Запись прервалась. Можно повторить или написать ответ.");
            };
            job.stop = () => {
                if (recorder.state === "recording") recorder.stop();
                release();
            };
            recorder.start();
            setSeconds(0);
            setStage("recording");
            job.timer = window.setTimeout(job.stop, 30_000);
            job.ticker = window.setInterval(() => setSeconds(s => Math.min(s + 1, 30)), 1000);
        } catch {
            stream?.getTracks().forEach(track => track.stop());
            if (!job.cancelled) {
                setStage("ready");
                setMessage("Нет доступа к микрофону. Проверьте разрешение браузера или ответьте текстом.");
            }
        }
    }

    function listen() {
        const audio = recording.current?.audio;
        if (!audio) return;
        silence();
        if (playing) { audio.pause(); setPlaying(false); return; }
        audio.currentTime = 0;
        setPlaying(true);
        void audio.play().catch(() => { setPlaying(false); setMessage("Не удалось воспроизвести запись."); });
    }

    function submit() {
        if (busy || !draft.trim()) return;
        clear();
        silence();
        onSubmit(draft.trim());
    }

    return <div className="space-y-3">
        <label className="block text-sm font-bold">Ваш ответ
            <textarea className="demo-input mt-2 block min-h-23! resize-y" ref={editor} value={draft} autoComplete="off" spellCheck={false}
                onChange={event => setDraft(event.target.value)} disabled={busy} maxLength={900}
                onKeyDown={e => { if ((e.ctrlKey || e.metaKey) && e.key === "Enter") submit(); }}
                placeholder={voice ? "Ответьте в микрофон или напишите реплику…" : "Напишите, что вы скажете клиенту…"} />
        </label>
        <div className="flex flex-wrap items-center gap-2">
            {stage === "ready" && <button className="demo-control" onClick={begin}><Icon name="mic" size={18}/>{clip ? "Записать ещё" : "Ответить голосом"}</button>}
            {stage === "recording" && <button className="demo-control text-negative!" onClick={() => recording.current?.stop?.()}>
                <span className="size-2 rounded-full bg-heart"/>Остановить · {seconds} с
            </button>}
            {busy && <button className="demo-link px-2" onClick={clear}>Отменить</button>}
            {clip && !busy && <button className="demo-control" onClick={listen}>{playing ? "Пауза" : "Моя запись"}</button>}
            {example && !busy && <button className="demo-link px-2" onClick={() => { setDraft(example); editor.current?.focus(); }}>Взять пример</button>}
            <button className="demo-primary ml-auto" onClick={submit} disabled={!draft.trim() || busy}>{action}<Icon name="send" size={17}/></button>
        </div>
        <p role="status" className="demo-note">{stage === "permission" ? "Разрешите браузеру доступ к микрофону."
            : stage === "recording" ? "Идёт запись. Через 30 секунд она завершится автоматически."
            : stage === "processing" ? "Распознаём речь на этом компьютере…"
            : message || "До 30 секунд. Аудио обрабатывается локально и не сохраняется. Используйте вымышленные сведения."}</p>
    </div>;
}
