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

export async function transcript(clip: Blob, signal: AbortSignal): Promise<string> {
    const info = await fetch("/voice", { signal, credentials: "omit" });
    if (!info.ok || !(await info.json()).available) {
        throw new Error("На этом компьютере нет модели распознавания. Прослушайте запись и введите ответ вручную.");
    }
    const audio = new OfflineAudioContext(1, 1, 16000);
    const buffer = await audio.decodeAudioData(await clip.arrayBuffer());
    const samples = buffer.getChannelData(0).subarray(0, 30 * 16000);
    if (samples.length < 6400 || !samples.some(value => Math.abs(value) > .015)) {
        throw new Error("Почти ничего не слышно. Повторите запись ближе к микрофону или введите текст.");
    }
    const response = await fetch("/voice", {
        method: "POST", credentials: "omit", signal, body: wave(samples),
        headers: { "Content-Type": "audio/wav", "X-Demo-Voice": "1" },
    });
    if (!response.ok) throw new Error("Не удалось распознать речь. Прослушайте запись и введите ответ вручную.");
    return (await response.json()).text.trim();
}

declare const __DEMO_LINES__: Record<string, string>;
let cancelLine: (() => void) | undefined;

export function silence() {
    cancelLine?.();
    cancelLine = undefined;
}

export function speakLocally(text: string, onError: () => void, onEnd: () => void) {
    silence();
    const file = typeof __DEMO_LINES__ === "undefined" ? undefined : __DEMO_LINES__[text];
    if (file) {
        const audio = new Audio(file);
        const stop = () => {
            audio.pause();
            onEnd();
        };
        cancelLine = stop;
        audio.onended = () => { if (cancelLine === stop) silence(); };
        void audio.play().catch(() => {
            if (cancelLine === stop) { silence(); onError(); }
        });
        return;
    }
    const engine = window.speechSynthesis;
    const voice = engine?.getVoices().find(v => v.localService && /^ru[-_]/i.test(v.lang));
    if (!voice) {
        onError();
        return;
    }
    const phrase = new SpeechSynthesisUtterance(text);
    phrase.lang = "ru-RU";
    phrase.voice = voice;
    const stop = () => {
        phrase.onend = phrase.onerror = null;
        engine.cancel();
        onEnd();
    };
    cancelLine = stop;
    phrase.onend = () => { if (cancelLine === stop) { cancelLine = undefined; onEnd(); } };
    phrase.onerror = () => { if (cancelLine === stop) { cancelLine = undefined; onError(); } };
    engine.speak(phrase);
}
