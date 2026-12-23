import { useCallback, useEffect, useRef, useState } from "react";
import type { Industry } from "./domain";
import { send, services, type Line } from "./training";

export function wave(samples: Float32Array): ArrayBuffer {
    const data = new ArrayBuffer(44 + samples.length * 2);
    const view = new DataView(data);
    function word(offset: number, text: string) {
        for (let i = 0; i < text.length; i++) view.setUint8(offset + i, text.charCodeAt(i));
    }
    word(0, "RIFF");
    view.setUint32(4, data.byteLength - 8, true);
    word(8, "WAVEfmt ");
    view.setUint32(16, 16, true);
    view.setUint16(20, 1, true);
    view.setUint16(22, 1, true);
    view.setUint32(24, 16000, true);
    view.setUint32(28, 32000, true);
    view.setUint16(32, 2, true);
    view.setUint16(34, 16, true);
    word(36, "data");
    view.setUint32(40, samples.length * 2, true);
    for (let i = 0; i < samples.length; i++) {
        const sample = Math.max(-1, Math.min(1, samples[i]));
        view.setInt16(44 + i * 2, sample * (sample < 0 ? 32768 : 32767), true);
    }
    return data;
}

interface Recognition {
    lang: string;
    processLocally: boolean;
    interimResults: boolean;
    onerror: (event: { error: string }) => void;
    onresult: (event: { results: SpeechRecognitionResultList }) => void;
    onend: () => void;
    start: (track?: MediaStreamTrack) => void;
    stop: () => void;
    abort: () => void;
}
type Browser = {
    SpeechRecognition?: new () => Recognition;
    webkitSpeechRecognition?: new () => Recognition;
};

function analyser(context: AudioContext, source: AudioNode) {
    const scope = context.createAnalyser();
    scope.fftSize = 512;
    source.connect(scope);
    return scope;
}

async function managedInput(clip: Blob, industry: Industry, signal: AbortSignal) {
    const audio = new OfflineAudioContext(1, 1, 16000);
    const buffer = await audio.decodeAudioData(await clip.arrayBuffer());
    const samples = buffer.getChannelData(0).subarray(0, 30 * 16000);
    if (samples.length < 6400 || !samples.some(value => Math.abs(value) > .015)) throw new Error();
    const response = await send(`transcribe/${industry}`, wave(samples), signal);
    const result = await response.json();
    return result.text as string;
}

export function useMicrophone(industry: Industry, onAnswer: (text: string) => void) {
    const [stage, setStage] = useState<"idle" | "request" | "listening" | "recognizing">("idle");
    const [interim, setInterim] = useState("");
    const [error, setError] = useState("");
    const [scope, setScope] = useState<AnalyserNode | null>(null);
    const interrupt = useRef<(() => void) | null>(null);
    const stop = useRef<(() => void) | null>(null);

    useEffect(() => () => interrupt.current?.(), []);

    function cancel() {
        interrupt.current?.();
        setScope(null);
        setInterim("");
        setStage("idle");
        setError("");
    }

    async function start() {
        if (interrupt.current) return;
        setError("");
        setInterim("");
        setStage("request");
        const request = new AbortController();
        const { signal } = request;
        let stream: MediaStream | undefined;
        let context: AudioContext | undefined;
        let capture: MediaRecorder | undefined;
        let recognition: Recognition | undefined;
        let timer = 0;
        let transcript = "";
        const release = () => {
            window.clearTimeout(timer);
            stream?.getTracks().forEach(track => track.stop());
            if (context?.state !== "closed") void context?.close();
        };
        const interruptSession = () => {
            request.abort();
            if (capture?.state === "recording") capture.stop();
            recognition?.abort();
            release();
            stop.current = interrupt.current = null;
        };
        interrupt.current = interruptSession;
        function finish(text: string, reason?: string) {
            if (signal.aborted) return;
            interruptSession();
            setScope(null);
            setInterim("");
            setStage("idle");
            if (reason) setError(reason);
            else if (!text.trim()) setError("Не удалось разобрать речь. Попробуйте ещё раз или напишите ответ.");
            else onAnswer(text.trim().slice(0, 1500));
        }

        try {
            const config = await services(signal);
            if (signal.aborted) return;
            const browser = window as unknown as Browser;
            const Recognition = browser.SpeechRecognition ?? browser.webkitSpeechRecognition;
            if (config.transcription === "browser" && !Recognition) {
                finish("", "В этом браузере нет распознавания речи. Откройте звонок в Chrome или напишите ответ.");
                return;
            }
            if (!navigator.mediaDevices?.getUserMedia) {
                finish("", "Браузер заблокировал микрофон. Проверьте разрешения сайта.");
                return;
            }
            stream = await navigator.mediaDevices.getUserMedia({ audio: {
                noiseSuppression: true, echoCancellation: true, autoGainControl: true,
            } });
            if (signal.aborted) { release(); return; }
            context = new AudioContext();
            setScope(analyser(context, context.createMediaStreamSource(stream)));

            if (config.transcription === "service") {
                const clips: Blob[] = [];
                capture = new MediaRecorder(stream);
                capture.ondataavailable = event => clips.push(event.data);
                capture.onerror = () => finish("");
                capture.onstop = async () => {
                    if (signal.aborted) return;
                    try { finish(await managedInput(new Blob(clips, { type: capture?.mimeType }), industry, signal)); }
                    catch { finish(""); }
                };
                capture.start();
            } else if (Recognition) {
                recognition = new Recognition();
                recognition.lang = "ru-RU";
                recognition.processLocally = false;
                recognition.interimResults = true;
                recognition.onresult = event => {
                    if (signal.aborted) return;
                    transcript = Array.from(event.results, item => item[0].transcript).join(" ");
                    setInterim(transcript);
                };
                recognition.onerror = event => finish("", event.error === "not-allowed"
                    ? "Разрешите браузеру использовать микрофон и распознавать речь."
                    : event.error === "network" ? "Сервис распознавания недоступен. Проверьте сеть или напишите ответ." : undefined);
                recognition.onend = () => finish(transcript);
                recognition.start(stream.getAudioTracks()[0]);
            }
            setStage("listening");
            stop.current = () => {
                if (signal.aborted || !stop.current) return;
                stop.current = null;
                window.clearTimeout(timer);
                setStage("recognizing");
                if (capture?.state === "recording") capture.stop();
                recognition?.stop();
                stream?.getTracks().forEach(track => track.stop());
                timer = window.setTimeout(() => finish(""), 38000);
            };
            timer = window.setTimeout(() => stop.current?.(), 30_000);
        } catch (error) {
            finish("", error instanceof DOMException && error.name === "NotAllowedError"
                ? "Нет доступа к микрофону. Разрешите его в браузере или напишите ответ."
                : "Не удалось включить микрофон. Проверьте устройство или напишите ответ.");
        }
    }

    return { start, cancel, stop: () => stop.current?.(), stage, interim, scope, error, active: stage !== "idle" };
}

export function useSpeaker(industry: Industry, index: number, line: Line | undefined, enabled: boolean) {
    const [error, setError] = useState("");
    const [stage, setStage] = useState<"idle" | "synthesizing" | "playing">("idle");
    const [scope, setScope] = useState<AnalyserNode | null>(null);
    const [replay, repeat] = useState(0);
    const cancel = useRef<(() => void) | null>(null);
    const silence = useCallback(() => {
        cancel.current?.();
        setScope(null);
        setStage("idle");
        setError("");
    }, []);

    useEffect(() => {
        if (!line || !enabled) return;
        const request = new AbortController();
        let context: AudioContext | undefined;
        let source: AudioBufferSourceNode | undefined;
        async function speak(value: Line) {
            setError("");
            setStage("synthesizing");
            try {
                const response = await send("speech", { industry, index, text: value.text, signature: value.signature }, request.signal);
                const bytes = await response.arrayBuffer();
                if (request.signal.aborted) return;
                context = new AudioContext();
                source = context.createBufferSource();
                source.buffer = await context.decodeAudioData(bytes);
                if (request.signal.aborted) return;
                if (context.state === "suspended") {
                    throw new Error("Включите звук кнопкой воспроизведения.");
                }
                source.connect(context.destination);
                setScope(analyser(context, source));
                source.onended = () => { if (!request.signal.aborted) silence(); };
                source.start();
                setStage("playing");
            } catch {
                if (!request.signal.aborted) {
                    silence();
                    setError("Не удалось включить звук. Нажмите «Повторить» или продолжите по субтитрам.");
                }
            }
        }
        const start = window.setTimeout(() => void speak(line), 0);
        const dispose = () => {
            window.clearTimeout(start);
            request.abort();
            source?.disconnect();
            if (context?.state !== "closed") void context?.close();
        };
        cancel.current = dispose;
        return dispose;
    }, [industry, index, line, enabled, replay, silence]);

    return { stage, scope, error, silence, play: () => { silence(); repeat(n => n + 1); } };
}
