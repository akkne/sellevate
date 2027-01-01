import { withoutUnconfirmedTurn } from "@/features/voice/services/unconfirmed-turn";
import { afterEach, describe, it, expect, vi, beforeEach } from "vitest";
import type { WebSpeechClientOptions } from "@/features/voice/services/web-speech-client";
import { renderHook, act, cleanup } from "@testing-library/react";

vi.mock("@/features/voice/services/call-connection", () => ({
    CallConnection: class {
        id = "connection";
        async open() { return 300_000; }
        close() {}
    },
}));

const post = vi.fn();
const play = vi.fn(async () => {});
const stopMicrophone = vi.fn();
const pauseMicrophone = vi.fn();
const resumeMicrophone = vi.fn();
const pausePlayback = vi.fn();
const releaseAudio = vi.fn();
let audio: HTMLAudioElement;
let speech: WebSpeechClientOptions;
vi.mock("@/shared/api/api-client", () => ({
    apiClient: { post: (...args: unknown[]) => post(...args) },
}));

vi.mock("@/features/voice/services/web-speech-client", () => ({
    isWebSpeechSupported: () => true,
    WebSpeechClient: class {
        constructor(options: WebSpeechClientOptions) { speech = options; }
        start = vi.fn(async () => { speech.onStateChange?.("listening"); });
        stop = stopMicrophone;
        pause = pauseMicrophone;
        resume = resumeMicrophone;
    },
}));

vi.mock("@/features/voice/hooks/use-voice-config", () => ({
    useVoiceConfig: () => ({ data: { enabled: true, vadSilenceMs: 1200 } }),
}));

import { useVoice } from "@/features/voice/hooks/use-voice";

// Exercise the real frame decoder, queue and speech endpointer. Only the devices and server are fake.
function frame(text: string, audioBytes = 0, final = false, terminal = false) {
    const encoded = new TextEncoder().encode(text);
    const bytes = new Uint8Array(12 + encoded.length + audioBytes);
    const view = new DataView(bytes.buffer);
    view.setUint32(0, (final ? 1 : 0) | (terminal ? 2 : 0));
    view.setUint32(4, encoded.length);
    bytes.set(encoded, 8);
    view.setUint32(8 + encoded.length, audioBytes);
    return bytes;
}

function reply(...frames: Uint8Array[]) {
    return new Response(new ReadableStream({
        start(controller) {
            for (const chunk of frames) controller.enqueue(chunk);
            controller.close();
        },
    }));
}

type VoiceResult = { current: ReturnType<typeof useVoice> };

async function say(result: VoiceResult, text = "Реплика") {
    await act(async () => {
        speech.onResult(text, true);
        result.current.sendTurn();
    });
}

async function startCall() {
    const onAiResponse = vi.fn();
    const onAiText = vi.fn();
    const onTranscript = vi.fn();
    const { result } = renderHook(() => useVoice({
        sessionId: "sess-1", modeVoiceEnabled: true, enableTurnControls: true, onAiResponse, onAiText, onTranscript,
    }));
    await act(async () => { await result.current.startVoice(); });
    return { result, onAiResponse, onAiText, onTranscript };
}

describe("useVoice — session lifecycle", () => {
    beforeEach(() => {
        vi.clearAllMocks();
        post.mockReset();
        post.mockResolvedValueOnce({ id: "sess-1" }).mockResolvedValueOnce({ id: "sess-2" });
        localStorage.removeItem("sellevate.voice.turnMode");
        audio = document.createElement("audio");
        audio.play = play;
        audio.pause = pausePlayback;
        audio.load = vi.fn();
        vi.stubGlobal("Audio", class { constructor() { return audio; } });
        let sequence = 0;
        vi.stubGlobal("URL", class extends URL {
            static createObjectURL = () => `blob:voice-${++sequence}`;
            static revokeObjectURL = releaseAudio;
        });
    });

    afterEach(() => {
        cleanup();
        vi.useRealTimers();
        vi.unstubAllGlobals();
        localStorage.removeItem("sellevate.voice.turnMode");
    });

    it("unlocks audio during pickup and keeps it across callback changes", async () => {
        const { result, rerender } = renderHook(() =>
            useVoice({ sessionId: null, modeVoiceEnabled: true, bundleId: "b1", modeId: "m1", onError: vi.fn() })
        );
        await act(async () => {
            const started = result.current.startVoice();
            expect(play).toHaveBeenCalledOnce();
            expect(post).not.toHaveBeenCalled();
            await started;
        });
        rerender();
        expect(audio.isConnected).toBe(true);
    });

    it("creates a session on the first call and reports it as ready", async () => {
        const onSessionReady = vi.fn();
        const { result } = renderHook(() =>
            useVoice({ sessionId: null, modeVoiceEnabled: true, bundleId: "b1", modeId: "m1", onSessionReady })
        );

        await act(async () => {
            await result.current.startVoice();
        });

        expect(post).toHaveBeenCalledWith("/dialog/sessions", { bundleId: "b1", modeId: "m1" });
        expect(onSessionReady).toHaveBeenCalledWith("sess-1");
    });

    it("reports a session handed in from outside as ready without creating a new one", async () => {
        const onSessionReady = vi.fn();
        const { result } = renderHook(() =>
            useVoice({ sessionId: "pre-started", modeVoiceEnabled: true, bundleId: "b1", modeId: "m1", onSessionReady })
        );

        await act(async () => {
            await result.current.startVoice();
        });

        expect(post).not.toHaveBeenCalled();
        expect(onSessionReady).toHaveBeenCalledWith("pre-started");
    });

    it("keeps the session when only listening is stopped", async () => {
        // The chat mic button toggles voice input off and on inside one dialog — that must not
        // abandon the conversation and start a new one.
        const onSessionReady = vi.fn();
        const { result } = renderHook(() =>
            useVoice({ sessionId: null, modeVoiceEnabled: true, bundleId: "b1", modeId: "m1", onSessionReady })
        );

        await act(async () => {
            await result.current.startVoice();
        });
        act(() => {
            result.current.stopVoice();
        });
        await act(async () => {
            await result.current.startVoice();
        });

        expect(post).toHaveBeenCalledTimes(1);
        expect(onSessionReady).toHaveBeenLastCalledWith("sess-1");
    });

    it("creates a fresh session for the next call after a hang-up", async () => {
        // Regression: the completed session used to be reused, the backend rejected it, and the
        // caller never got a "session ready" — the call hung on «Соединение…» and, once ended,
        // on «Готовим разбор…» forever.
        const onSessionReady = vi.fn();
        const { result } = renderHook(() =>
            useVoice({ sessionId: null, modeVoiceEnabled: true, bundleId: "b1", modeId: "m1", onSessionReady })
        );

        await act(async () => {
            await result.current.startVoice();
        });
        act(() => {
            result.current.stopVoice();
            result.current.endSession();
        });
        await act(async () => {
            await result.current.startVoice();
        });

        expect(post).toHaveBeenCalledTimes(2);
        expect(onSessionReady).toHaveBeenLastCalledWith("sess-2");
    });

    it("reports a turn that came back with nothing instead of leaving the persona silent", async () => {
        // Regression: an empty stream (backend refused the session) looked exactly like a broken
        // microphone — the persona simply never answered and nothing was shown.
        const onError = vi.fn();
        vi.stubGlobal("fetch", vi.fn(async () => reply()));
        const { result } = renderHook(() =>
            useVoice({ sessionId: null, modeVoiceEnabled: true, enableTurnControls: true, bundleId: "b1", modeId: "m1", onError })
        );

        await act(async () => {
            await result.current.startVoice();
        });
        await say(result, "Здравствуйте");

        expect(onError).toHaveBeenCalledWith(
            expect.objectContaining({ message: "Собеседник не ответил. Попробуйте сказать ещё раз" })
        );
    });

    it("убирает только последнюю неподтверждённую пару из чата или субтитров", () => {
        const previous = [{ role: "user", text: "Разговор начат" }, { role: "assistant", text: "Слушаю" }];
        const partial = [...previous, { role: "user", text: "Как поступим?" }, { role: "assistant", text: "Я…" }];
        expect(withoutUnconfirmedTurn(partial, "Как поступим?")).toEqual(previous);
        expect(withoutUnconfirmedTurn(partial, "Другой разговор")).toBe(partial);
        expect(withoutUnconfirmedTurn([{ role: "user", content: "Здравствуйте" }], "Здравствуйте")).toEqual([]);
    });

    it("не завершает звонок по обрывку ответа без подтверждения записи", async () => {
        const onError = vi.fn();
        const onTurnFailed = vi.fn();
        const onAiResponse = vi.fn();
        vi.stubGlobal("fetch", vi.fn(async () => reply(frame("До свидания.", 0, false, true))));
        const { result } = renderHook(() => useVoice({
            sessionId: "session", modeVoiceEnabled: true, enableTurnControls: true, onError, onAiResponse, onTurnFailed,
        }));
        await act(async () => { await result.current.startVoice(); });
        await say(result, "До свидания");
        expect(onAiResponse).not.toHaveBeenCalled();
        expect(onTurnFailed).toHaveBeenCalledExactlyOnceWith("До свидания");
        expect(onError).toHaveBeenCalledWith(expect.objectContaining({ message: expect.stringContaining("Связь прервалась") }));
        expect(result.current.canInterrupt).toBe(false);
    });

    it("explains a turn refused because the call is already over (409)", async () => {
        const onError = vi.fn();
        vi.stubGlobal("fetch", vi.fn(async () => ({ ok: false, status: 409 })));
        const { result } = renderHook(() =>
            useVoice({ sessionId: null, modeVoiceEnabled: true, enableTurnControls: true, bundleId: "b1", modeId: "m1", onError })
        );

        await act(async () => {
            await result.current.startVoice();
        });
        await say(result, "Здравствуйте");

        expect(onError).toHaveBeenCalledWith(
            expect.objectContaining({ message: "Этот звонок уже завершён. Начните новый" })
        );
    });

    it("releases the mic on a terminal frame and lets the farewell finish playing", async () => {
        vi.stubGlobal("fetch", vi.fn(async () => reply(frame("Всего доброго.", 8), frame("", 0, true, true))));
        const { result, onAiResponse } = await startCall();
        await say(result);
        act(() => { audio.dispatchEvent(new Event("playing")); });

        expect(onAiResponse).toHaveBeenCalledExactlyOnceWith("Всего доброго.", true, "sess-1");
        expect(stopMicrophone).toHaveBeenCalledOnce();
        expect(result.current.canInterrupt).toBe(false);
        expect(result.current.interruptPlayback()).toBe(false);
        expect(releaseAudio).not.toHaveBeenCalled();
        act(() => { audio.dispatchEvent(new Event("ended")); });
        expect(resumeMicrophone).not.toHaveBeenCalled();
        expect(result.current.state).toBe("idle");
    });

    it("interrupts a confirmed playing reply once, keeps its full text and resumes the same manual session", async () => {
        const fetchReply = vi.fn(async () => reply(frame("Пришлите расчёт.", 8), frame("Сравню цены.", 8), frame("", 0, true)));
        vi.stubGlobal("fetch", fetchReply);
        const { result, onAiResponse, onTranscript, onAiText } = await startCall();
        await say(result, "Что важно при выборе?");
        expect(pauseMicrophone).toHaveBeenCalledOnce();
        expect(result.current.canInterrupt).toBe(false);
        expect(result.current.interruptPlayback()).toBe(false);
        act(() => { audio.dispatchEvent(new Event("playing")); });
        expect(result.current.canInterrupt).toBe(true);
        const interrupt = result.current.interruptPlayback;
        const lateEnded = audio.onended;
        const initialPauses = pausePlayback.mock.calls.length;

        act(() => {
            speech.onSpeechStart?.();
            speech.onResult("Фоновый шум", true);
            speech.onSpeechEnd?.();
            speech.onStateChange?.("listening");
            result.current.sendTurn();
        });
        expect(result.current.state).toBe("playing");
        expect(result.current.currentTranscript).toBe("");
        expect(resumeMicrophone).not.toHaveBeenCalled();

        act(() => {
            expect(interrupt()).toBe(true);
            expect(interrupt()).toBe(false);
            lateEnded?.call(audio, new Event("ended"));
        });
        expect(result.current.state).toBe("listening");
        expect(result.current.canInterrupt).toBe(false);
        expect(pausePlayback).toHaveBeenCalledTimes(initialPauses + 1);
        expect(releaseAudio).toHaveBeenCalledExactlyOnceWith("blob:voice-1");
        expect(audio.onended).toBeNull();
        expect(play).toHaveBeenCalledTimes(2); // Pickup and the first fragment only.
        expect(resumeMicrophone).toHaveBeenCalledOnce();
        expect(stopMicrophone).not.toHaveBeenCalled();
        expect(fetchReply).toHaveBeenCalledOnce();
        expect(onAiResponse).toHaveBeenCalledExactlyOnceWith("Пришлите расчёт. Сравню цены.", false, "sess-1");
        expect(onAiText.mock.calls.flat()).toEqual(["Пришлите расчёт.", "Сравню цены."]);
        expect(onTranscript).toHaveBeenCalledExactlyOnceWith("Что важно при выборе?");

        await say(result, "С чем сравните?");
        expect(fetchReply).toHaveBeenCalledTimes(2);
        expect(post).not.toHaveBeenCalled();
        expect(onTranscript).toHaveBeenLastCalledWith("С чем сравните?");
        act(() => { audio.dispatchEvent(new Event("playing")); });
        expect(interrupt()).toBe(false);
        expect(result.current.canInterrupt).toBe(true);
        expect(result.current.turnMode).toBe("manual");
    });

    it.each([false, true])("waits for the final frame while sound is playing, terminal = %s", async (terminal) => {
        let wire!: ReadableStreamDefaultController<Uint8Array>;
        const response = new Response(new ReadableStream({
            start(controller) {
                wire = controller;
                wire.enqueue(frame("Спасибо.", 8));
            },
        }));
        vi.stubGlobal("fetch", vi.fn(async () => response));
        const { result, onAiResponse } = await startCall();
        await say(result);
        act(() => { audio.dispatchEvent(new Event("playing")); });
        expect(result.current.state).toBe("playing");
        expect(result.current.canInterrupt).toBe(false);
        expect(result.current.interruptPlayback()).toBe(false);
        expect(onAiResponse).not.toHaveBeenCalled();

        await act(async () => {
            wire.enqueue(frame("", 0, true, terminal));
            wire.enqueue(frame("Лишний кадр", 8));
            wire.close();
        });
        expect(onAiResponse).toHaveBeenCalledExactlyOnceWith("Спасибо.", terminal, "sess-1");
        expect(result.current.canInterrupt).toBe(!terminal);
        const interrupt = result.current.interruptPlayback;
        act(() => { audio.dispatchEvent(new Event("ended")); });
        expect(interrupt()).toBe(false);
        expect(result.current.canInterrupt).toBe(false);
        expect(resumeMicrophone).toHaveBeenCalledTimes(terminal ? 0 : 1);
    });

    it("does not offer an interruption if the stream ended before confirmation", async () => {
        vi.stubGlobal("fetch", vi.fn(async () => reply(frame("Вернусь с ответом.", 8))));
        const { result, onAiResponse } = await startCall();
        await say(result);
        act(() => { audio.dispatchEvent(new Event("playing")); });
        expect(result.current.state).toBe("error");
        expect(onAiResponse).not.toHaveBeenCalled();
        expect(result.current.canInterrupt).toBe(false);
        expect(result.current.interruptPlayback()).toBe(false);
        act(() => { audio.dispatchEvent(new Event("ended")); });
        expect(resumeMicrophone).toHaveBeenCalledOnce();
    });

    it("does not revive a reply when audio ends before confirmation arrives", async () => {
        let wire!: ReadableStreamDefaultController<Uint8Array>;
        const response = new Response(new ReadableStream({
            start(controller) {
                wire = controller;
                wire.enqueue(frame("Хорошо.", 8));
            },
        }));
        vi.stubGlobal("fetch", vi.fn(async () => response));
        const { result, onAiResponse } = await startCall();
        await say(result);
        act(() => {
            audio.dispatchEvent(new Event("playing"));
            audio.dispatchEvent(new Event("ended"));
        });
        expect(result.current.canInterrupt).toBe(false);
        await act(async () => {
            wire.enqueue(frame("", 0, true));
            wire.close();
        });
        expect(result.current.canInterrupt).toBe(false);
        expect(result.current.state).toBe("listening");
        expect(resumeMicrophone).toHaveBeenCalledOnce();
        expect(onAiResponse).toHaveBeenCalledExactlyOnceWith("Хорошо.", false, "sess-1");
    });

    it("keeps automatic submission after a pause and never submits noise from the reply", async () => {
        vi.useFakeTimers();
        localStorage.setItem("sellevate.voice.turnMode", "pause");
        const fetchReply = vi.fn(async () => reply(frame("Продолжайте.", 8), frame("", 0, true)));
        vi.stubGlobal("fetch", fetchReply);
        const { result, onTranscript } = await startCall();
        expect(result.current.turnMode).toBe("pause");
        act(() => speech.onResult("Предложу два варианта.", true));
        await act(async () => { await vi.advanceTimersByTimeAsync(3000); });
        act(() => {
            audio.dispatchEvent(new Event("playing"));
            speech.onResult("Эхо", true);
        });
        await act(async () => { await vi.advanceTimersByTimeAsync(3500); });
        expect(fetchReply).toHaveBeenCalledOnce();
        expect(result.current.canInterrupt).toBe(true);
        act(() => { expect(result.current.interruptPlayback()).toBe(true); });
        expect(result.current.turnMode).toBe("pause");
        act(() => speech.onResult("Уточню один момент.", true));
        await act(async () => { await vi.advanceTimersByTimeAsync(2999); });
        expect(fetchReply).toHaveBeenCalledOnce();
        await act(async () => { await vi.advanceTimersByTimeAsync(1); });
        expect(fetchReply).toHaveBeenCalledTimes(2);
        expect(onTranscript.mock.calls.flat()).toEqual(["Предложу два варианта.", "Уточню один момент."]);
    });

    it("never reopens a closed call through a stale interrupt or speech event", async () => {
        vi.stubGlobal("fetch", vi.fn(async () => reply(frame("Обсудим?", 8, true))));
        const { result } = await startCall();
        await say(result);
        act(() => { audio.dispatchEvent(new Event("playing")); });
        expect(result.current.canInterrupt).toBe(true);
        const interrupt = result.current.interruptPlayback;
        act(() => {
            result.current.stopVoice();
            result.current.endSession();
            expect(interrupt()).toBe(false);
            speech.onSpeechStart?.();
            speech.onResult("Поздняя реплика", true);
            speech.onSpeechEnd?.();
            audio.dispatchEvent(new Event("ended"));
        });
        expect(result.current.state).toBe("idle");
        expect(result.current.canInterrupt).toBe(false);
        expect(result.current.currentTranscript).toBe("");
        expect(resumeMicrophone).not.toHaveBeenCalled();
        expect(fetch).toHaveBeenCalledOnce();
    });

    it("ignores a late response from a previous connection after redial", async () => {
        let deliver!: (response: Response) => void;
        const firstReply = new Promise<Response>((resolve) => { deliver = resolve; });
        vi.stubGlobal("fetch", vi.fn().mockReturnValueOnce(firstReply).mockResolvedValueOnce(reply(frame("Новый ответ", 8, true))));
        const { result, onAiResponse } = await startCall();
        await say(result);
        act(() => { result.current.stopVoice(); });
        await act(async () => { await result.current.startVoice(); });
        await say(result);
        act(() => { audio.dispatchEvent(new Event("playing")); });
        await act(async () => { deliver(reply(frame("Старое прощание", 8, true, true))); });
        expect(onAiResponse).toHaveBeenCalledExactlyOnceWith("Новый ответ", false, "sess-1");
        expect(result.current.canInterrupt).toBe(true);
        expect(releaseAudio).not.toHaveBeenCalled();
        expect(resumeMicrophone).not.toHaveBeenCalled();
    });

    it("creates a fresh session for the next call after the persona ended the previous one", async () => {
        const onSessionReady = vi.fn();
        const { result } = renderHook(() =>
            useVoice({ sessionId: null, modeVoiceEnabled: true, bundleId: "b1", modeId: "m1", onSessionReady })
        );

        await act(async () => {
            await result.current.startVoice();
        });
        act(() => {
            result.current.endSession();
        });
        await act(async () => {
            await result.current.startVoice();
        });

        expect(post).toHaveBeenCalledTimes(2);
        expect(onSessionReady).toHaveBeenLastCalledWith("sess-2");
    });
});
