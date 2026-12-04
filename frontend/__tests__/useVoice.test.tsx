import { describe, it, expect, vi, beforeEach } from "vitest";
import { renderHook, act } from "@testing-library/react";

vi.mock("@/features/voice/services/call-connection", () => ({
    CallConnection: class {
        id = "connection";
        async open() { return 300_000; }
        close() {}
    },
}));

const post = vi.fn();
const preparePlayback = vi.fn(async () => {});
const destroy = vi.fn();
const stopMicrophone = vi.fn();
const resumeMicrophone = vi.fn();
const stopPlayback = vi.fn();
let finishPlayback: (() => void) | undefined;
vi.mock("@/shared/api/api-client", () => ({
    apiClient: { post: (...args: unknown[]) => post(...args) },
}));

vi.mock("@/features/voice/services/web-speech-client", () => ({
    isWebSpeechSupported: () => true,
    WebSpeechClient: class {
        start = vi.fn(async () => {});
        stop = stopMicrophone;
        pause = vi.fn();
        resume = resumeMicrophone;
    },
}));

vi.mock("@/features/voice/services/call-audio-player", () => ({
    CallAudioPlayer: class {
        constructor(options: { onStateChange: (state: string) => void }) {
            finishPlayback = () => options.onStateChange("ended");
        }
        preparePlayback = preparePlayback;
        beginQueue = vi.fn();
        enqueue = vi.fn(async () => {});
        markQueueComplete = vi.fn();
        stop = stopPlayback;
        destroy = destroy;
    },
}));

vi.mock("@/features/voice/hooks/use-voice-config", () => ({
    useVoiceConfig: () => ({ data: { enabled: true, vadSilenceMs: 1200 } }),
}));

let streamedFrames: { text: string; audio: ArrayBuffer; isFinal: boolean; isStopSignal: boolean }[] = [];
vi.mock("@/features/voice/services/voice-stream-reader", () => ({
    VoiceStreamReader: class {
        async *read() {
            for (const frame of streamedFrames) yield frame;
        }
    },
}));

let emitUtterance: ((utterance: string) => void) | null = null;
vi.mock("@/features/voice/services/speech-endpointer", () => ({
    SpeechEndpointer: class {
        currentText = "";
        constructor(options: { onUtterance: (utterance: string) => void }) {
            emitUtterance = options.onUtterance;
        }
        handleResult = vi.fn();
        reset = vi.fn();
    },
}));

import { useVoice } from "@/features/voice/hooks/use-voice";

describe("useVoice — session lifecycle", () => {
    beforeEach(() => {
        preparePlayback.mockClear();
        destroy.mockClear();
        stopMicrophone.mockClear();
        resumeMicrophone.mockClear();
        stopPlayback.mockClear();
        post.mockReset();
        post.mockResolvedValueOnce({ id: "sess-1" }).mockResolvedValueOnce({ id: "sess-2" });
        emitUtterance = null;
        streamedFrames = [];
    });

    it("unlocks audio during pickup and keeps it across callback changes", async () => {
        const { result, rerender } = renderHook(() =>
            useVoice({ sessionId: null, modeVoiceEnabled: true, bundleId: "b1", modeId: "m1", onError: vi.fn() })
        );
        await act(async () => {
            const started = result.current.startVoice();
            expect(preparePlayback).toHaveBeenCalledOnce();
            expect(post).not.toHaveBeenCalled();
            await started;
        });
        rerender();
        expect(destroy).not.toHaveBeenCalled();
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
        vi.stubGlobal("fetch", vi.fn(async () => ({ ok: true, status: 200 })));
        const { result } = renderHook(() =>
            useVoice({ sessionId: null, modeVoiceEnabled: true, bundleId: "b1", modeId: "m1", onError })
        );

        await act(async () => {
            await result.current.startVoice();
        });
        await act(async () => {
            emitUtterance?.("Здравствуйте");
        });

        expect(onError).toHaveBeenCalledWith(
            expect.objectContaining({ message: "Собеседник не ответил. Попробуйте сказать ещё раз" })
        );
        vi.unstubAllGlobals();
    });

    it("explains a turn refused because the call is already over (409)", async () => {
        const onError = vi.fn();
        vi.stubGlobal("fetch", vi.fn(async () => ({ ok: false, status: 409 })));
        const { result } = renderHook(() =>
            useVoice({ sessionId: null, modeVoiceEnabled: true, bundleId: "b1", modeId: "m1", onError })
        );

        await act(async () => {
            await result.current.startVoice();
        });
        await act(async () => {
            emitUtterance?.("Здравствуйте");
        });

        expect(onError).toHaveBeenCalledWith(
            expect.objectContaining({ message: "Этот звонок уже завершён. Начните новый" })
        );
        vi.unstubAllGlobals();
    });

    it("releases the mic on a terminal frame and lets the farewell finish playing", async () => {
        const onAiResponse = vi.fn();
        vi.stubGlobal("fetch", vi.fn(async () => ({ ok: true, status: 200 })));
        try {
            const { result } = renderHook(() => useVoice({
                sessionId: null, modeVoiceEnabled: true, bundleId: "b1", modeId: "m1", onAiResponse,
            }));
            await act(async () => { await result.current.startVoice(); });
            streamedFrames = [
                { text: "Всего доброго.", audio: new ArrayBuffer(8), isFinal: false, isStopSignal: false },
                { text: "", audio: new ArrayBuffer(0), isFinal: true, isStopSignal: true },
            ];
            await act(async () => { emitUtterance?.("Реплика"); });

            expect(onAiResponse).toHaveBeenCalledWith("Всего доброго.", true, "sess-1");
            expect(stopMicrophone).toHaveBeenCalledOnce();
            expect(stopPlayback).not.toHaveBeenCalled();
            act(() => finishPlayback?.());
            expect(resumeMicrophone).not.toHaveBeenCalled();
            expect(result.current.state).toBe("idle");
        } finally {
            vi.unstubAllGlobals();
        }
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
