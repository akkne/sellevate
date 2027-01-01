import { useCallback, useEffect, useRef, useState } from "react";
import { apiClient } from "@/shared/api/api-client";
import { EnvironmentConfiguration } from "@/config/environment";
import { CallConnection, callLimitMessage } from "@/features/voice/services/call-connection";
import { WebSpeechClient, isWebSpeechSupported } from "@/features/voice/services/web-speech-client";
import type { WebSpeechState } from "@/features/voice/services/web-speech-client";
import { CallAudioPlayer } from "@/features/voice/services/call-audio-player";
import type { AudioPlayerState } from "@/features/voice/services/audio-player";
import { SpeechEndpointer, type VoiceTurnMode } from "@/features/voice/services/speech-endpointer";
import { VoiceStreamReader } from "@/features/voice/services/voice-stream-reader";
import { VoiceApiRoutes } from "@/features/voice/constants/voice-api-routes";
import { useVoiceConfig } from "@/features/voice/hooks/use-voice-config";
import type { VoicePipelineState } from "@/features/voice/types/voice-pipeline-state";
import type { UseVoiceOptions } from "@/features/voice/types/use-voice-options";

export type { VoicePipelineState } from "@/features/voice/types/voice-pipeline-state";
export type { UseVoiceOptions } from "@/features/voice/types/use-voice-options";

const turnModeStorageKey = "sellevate.voice.turnMode";
const callPauseMs = 3000;

interface ReplyPlayback {
    sessionId: string;
}

export function useVoice(options: UseVoiceOptions) {
    const { sessionId, modeVoiceEnabled, enableTurnControls = false, bundleId, modeId, companyContext, onSessionReady, onCallEnded, onTranscript, onTurnFailed, onAiText, onAiResponse, onError } = options;

    const [state, setState] = useState<VoicePipelineState>("idle");
    const [startingAllowanceSeconds, setStartingAllowanceSeconds] = useState<number | null>(null);
    const [currentTranscript, setCurrentTranscript] = useState("");
    const [isVoiceAvailable, setIsVoiceAvailable] = useState(false);

    const speechClientRef = useRef<WebSpeechClient | null>(null);
    const audioPlayerRef = useRef<CallAudioPlayer | null>(null);
    const onErrorRef = useRef(onError);
    const endpointerRef = useRef<SpeechEndpointer | null>(null);
    const [turnMode, setTurnMode] = useState<VoiceTurnMode>(enableTurnControls ? "manual" : "pause");
    const turnModeRef = useRef(turnMode);
    const applyTurnMode = useCallback((mode: VoiceTurnMode) => {
        turnModeRef.current = mode;
        endpointerRef.current?.setMode(mode);
        setTurnMode(mode);
    }, []);

    useEffect(() => {
        if (!enableTurnControls) return;
        try {
            applyTurnMode(localStorage.getItem(turnModeStorageKey) === "pause" ? "pause" : "manual");
        } catch { /* Browser storage is optional. */ }
    }, [enableTurnControls, applyTurnMode]);

    const changeTurnMode = (mode: VoiceTurnMode) => {
        applyTurnMode(mode);
        try {
            localStorage.setItem(turnModeStorageKey, mode);
        } catch { /* The choice still applies to this call. */ }
    };

    const sendTurn = () => {
        if (turnModeRef.current === "manual" && !streamAbortRef.current && !playbackRef.current) {
            endpointerRef.current?.commit();
        }
    };

    const currentSessionIdRef = useRef<string | null>(sessionId);
    const streamAbortRef = useRef<AbortController | null>(null);
    const playbackRef = useRef<ReplyPlayback | null>(null);
    const [confirmedPlayback, setConfirmedPlayback] = useState<ReplyPlayback | null>(null);

    useEffect(() => {
        currentSessionIdRef.current = sessionId;
    }, [sessionId]);

    const { data: voiceConfig } = useVoiceConfig();
    const silenceMs = Math.max(enableTurnControls ? callPauseMs : 0, voiceConfig?.vadSilenceMs ?? 1200);

    useEffect(() => {
        const available = !!(voiceConfig?.enabled && modeVoiceEnabled && isWebSpeechSupported());
        setIsVoiceAvailable(available);
    }, [voiceConfig, modeVoiceEnabled]);

    useEffect(() => {
        onErrorRef.current = onError;
    }, [onError]);

    const clearPlayback = useCallback(() => {
        playbackRef.current = null;
        setConfirmedPlayback(null);
    }, []);

    const finishPlayback = useCallback(() => {
        clearPlayback();
        setState(speechClientRef.current ? "listening" : "idle");
        speechClientRef.current?.resume();
    }, [clearPlayback]);

    useEffect(() => {
        audioPlayerRef.current = new CallAudioPlayer({
            onStateChange: (playerState: AudioPlayerState) => {
                if (!playbackRef.current) return;
                if (playerState === "playing") {
                    setState("playing");
                } else if (playerState === "ended") {
                    finishPlayback();
                } else if (playerState === "error") {
                    clearPlayback();
                    setState("error");
                }
            },
            onError: (error: Error) => {
                onErrorRef.current?.(error);
            },
        });

        return () => {
            playbackRef.current = null;
            audioPlayerRef.current?.destroy();
        };
    }, [clearPlayback, finishPlayback]);

    const connectionRef = useRef<CallConnection | null>(null);
    const startAttempt = useRef(0);

    // The final frame confirms that the server saved this reply and is not hanging up.
    // Object identity keeps an old button from interrupting the next reply in the same call.
    const canInterrupt = state === "playing" && confirmedPlayback !== null &&
        (!sessionId || confirmedPlayback.sessionId === sessionId);
    const interruptPlayback = useCallback(() => {
        if (!canInterrupt || !confirmedPlayback || playbackRef.current !== confirmedPlayback ||
            confirmedPlayback.sessionId !== currentSessionIdRef.current || !connectionRef.current ||
            !speechClientRef.current || !audioPlayerRef.current) return false;

        audioPlayerRef.current.stop();
        finishPlayback();
        return true;
    }, [canInterrupt, confirmedPlayback, finishPlayback]);

    const stopTurn = useCallback(() => {
        streamAbortRef.current?.abort();
        streamAbortRef.current = null;
        clearPlayback();
        audioPlayerRef.current?.stop();
    }, [clearPlayback]);

    const closeConnection = useCallback(() => {
        startAttempt.current++;
        connectionRef.current?.close();
        connectionRef.current = null;
    }, []);

    const releaseMicrophone = useCallback(() => {
        endpointerRef.current?.reset();
        endpointerRef.current = null;

        speechClientRef.current?.stop();
        speechClientRef.current = null;

        setCurrentTranscript("");
    }, []);

    /**
     * The conversation itself is over (hang-up, or the persona ended the call). Releases the
     * microphone — the closing line keeps playing — and drops the session, which must never be
     * reused: the caller completes it right after and the backend refuses a completed session.
     * Clearing the ref is what forces the next `startVoice` to create a fresh one; the caller
     * resets its own `sessionId` state in the same tick, too late for the sync effect.
     *
     * Distinct from `stopVoice`, which only stops *listening* and keeps the session alive
     * (the chat mic button toggles voice input off and on within one dialog).
     */
    const endSession = useCallback(() => {
        closeConnection();
        releaseMicrophone();
        setConfirmedPlayback(null);
        currentSessionIdRef.current = null;
    }, [closeConnection, releaseMicrophone]);

    const processSpeech = useCallback(async (transcript: string) => {
        if (streamAbortRef.current || playbackRef.current) return;

        const activeSessionId = currentSessionIdRef.current;
        if (!transcript.trim() || !activeSessionId || !connectionRef.current) {
            setState("listening");
            return;
        }

        const controller = new AbortController();
        streamAbortRef.current = controller;
        setState("processing");
        onTranscript?.(transcript);

        // The phrase is committed to the subtitle history now — clear the interim
        // line immediately so it does not reappear as a duplicate once the
        // pipeline returns to listening/speaking.
        endpointerRef.current?.reset();
        setCurrentTranscript("");

        try {
            speechClientRef.current?.pause();

            const response = await fetch(`${EnvironmentConfiguration.apiBaseUrl}${VoiceApiRoutes.stream(activeSessionId)}`, {
                method: "POST",
                headers: {
                    "Content-Type": "application/json",
                    Authorization: `Bearer ${localStorage.getItem("accessToken")}`,
                },
                body: JSON.stringify({ transcript, connection: connectionRef.current.id }),
                signal: controller.signal,
            });

            if (controller.signal.aborted) return;
            if (response.status === 429) {
                const body = await response.json().catch(() => ({} as Record<string, unknown>));
                const period = (body.period as string) ?? "daily";
                if (period === "account") throw new Error(callLimitMessage());
                const limit = Math.round(((body.limitSeconds as number) ?? 0) / 60);
                throw new Error(
                    period === "monthly"
                        ? `Месячный лимит звонков (${limit} мин) исчерпан`
                        : `Дневной лимит звонков (${limit} мин) исчерпан`,
                );
            }
            if (response.status === 409) {
                // The session is finished or gone — every further turn would be silent.
                throw new Error("Этот звонок уже завершён. Начните новый");
            }
            if (!response.ok) {
                throw new Error(`Ошибка голосового запроса: ${response.status}`);
            }

            const playback = { sessionId: activeSessionId };
            playbackRef.current = playback;
            audioPlayerRef.current?.beginQueue();
            const aggregatedText: string[] = [];
            let stopSignal = false;

            let receivedAnyFrame = false;
            let receivedAudio = false;
            let receivedFinal = false;
            const streamReader = new VoiceStreamReader(response);
            for await (const frame of streamReader.read(controller.signal)) {
                if (controller.signal.aborted) break;
                receivedAnyFrame = true;
                if (frame.text) {
                    aggregatedText.push(frame.text);
                    onAiText?.(frame.text);
                }
                if (frame.isStopSignal) stopSignal = true;
                if (frame.audio.byteLength > 0) {
                    receivedAudio = true;
                    audioPlayerRef.current?.enqueue(frame.audio);
                }
                if (frame.isFinal) {
                    receivedFinal = true;
                    break;
                }
            }

            if (!controller.signal.aborted) {
                // An empty stream is a failed turn, not an answer. Saying nothing at all looks
                // exactly like a broken microphone from the user's side, so name it.
                if (!receivedAnyFrame) {
                    throw new Error("Собеседник не ответил. Попробуйте сказать ещё раз");
                }

                if (!receivedFinal) {
                    throw new Error("Связь прервалась до подтверждения ответа. Проверьте историю разговора.");
                }
                if (stopSignal) endSession();
                audioPlayerRef.current?.markQueueComplete();
                if (aggregatedText.length && !receivedAudio) {
                    onError?.(new Error("Ответ пришёл без озвучки"));
                }
                onAiResponse?.(aggregatedText.join(" "), stopSignal, activeSessionId);
                if (receivedAudio && !stopSignal &&
                    currentSessionIdRef.current === activeSessionId && playbackRef.current === playback) {
                    setConfirmedPlayback(playback);
                }
            }
        } catch (error) {
            if (controller.signal.aborted) return;
            onTurnFailed?.(transcript);
            if (playbackRef.current) {
                clearPlayback();
                audioPlayerRef.current?.stop();
            }
            if ((error as Error).name !== "AbortError") {
                onError?.(error instanceof Error ? error : new Error("Не удалось обработать голос"));
                setState("error");
            }
            speechClientRef.current?.resume();
        } finally {
            if (streamAbortRef.current === controller) {
                streamAbortRef.current = null;
            }
        }
    }, [clearPlayback, endSession, onTranscript, onTurnFailed, onAiText, onAiResponse, onError]);

    const preparePlayback = useCallback(async () => {
        try {
            await audioPlayerRef.current?.preparePlayback();
            return true;
        } catch (error) {
            if (error instanceof Error) onErrorRef.current?.(error);
            setState("error");
            return false;
        }
    }, []);

    const startVoice = useCallback(async () => {
        if (!isVoiceAvailable || connectionRef.current) return false;
        if (playbackRef.current) stopTurn();
        const attempt = ++startAttempt.current;
        setStartingAllowanceSeconds(null);

        setState("initializing");
        if (!await preparePlayback() || attempt !== startAttempt.current) return false;

        let activeSessionId = currentSessionIdRef.current;
        if (!activeSessionId && bundleId && modeId) {
            try {
                const session = await apiClient.post<{ id: string }>("/dialog/sessions", {
                    bundleId,
                    modeId,
                    ...(companyContext ? { companyContext } : {}),
                });
                activeSessionId = session.id;
                if (attempt !== startAttempt.current) return false;
                currentSessionIdRef.current = activeSessionId;
            } catch (error) {
                onError?.(error instanceof Error ? error : new Error("Не удалось создать сессию"));
                setState("error");
                return false;
            }
        }

        if (!activeSessionId) {
            onError?.(new Error("Сессия недоступна"));
            setState("error");
            return false;
        }

        const connectedSession = activeSessionId;
        const stopWithError = (error: Error) => {
            if (attempt !== startAttempt.current) return;
            const connected = !!connectionRef.current;
            closeConnection();
            releaseMicrophone();
            stopTurn();
            setState("error");
            onErrorRef.current?.(error);
            if (connected && onCallEnded) {
                currentSessionIdRef.current = null;
                onCallEnded(connectedSession);
            }
        };

        try {
            endpointerRef.current = new SpeechEndpointer({
                silenceMs,
                mode: turnModeRef.current,
                onUtterance: (utterance: string) => {
                    processSpeech(utterance);
                },
            });

            // Trailing recognition events, including noise, cannot take the floor.
            const canListen = () => attempt === startAttempt.current && !streamAbortRef.current && !playbackRef.current;
            speechClientRef.current = new WebSpeechClient({
                language: "ru-RU",
                continuous: true,
                interimResults: true,
                onRecognitionRestart: () => {
                    if (canListen()) endpointerRef.current?.finishRecognitionSegment();
                },
                onResult: (transcript: string, isFinal: boolean) => {
                    if (!canListen()) return;

                    endpointerRef.current?.handleResult(transcript, isFinal);
                    setCurrentTranscript(endpointerRef.current?.currentText ?? "");
                },
                onError: stopWithError,
                onStateChange: (speechState: WebSpeechState) => {
                    if (!canListen()) return;
                    if (speechState === "listening") setState("listening");
                    else if (speechState === "error") setState("error");
                },
                onSpeechStart: () => {
                    if (!canListen()) return;
                    if (enableTurnControls) endpointerRef.current?.clearTimer();
                    setState("speaking");
                },
                onSpeechEnd: () => {
                    if (!canListen()) return;
                    if (enableTurnControls) endpointerRef.current?.scheduleCommit();
                    setState("listening");
                },
            });

            await speechClientRef.current.start();
            if (attempt !== startAttempt.current) return false;
            const connection = new CallConnection(connectedSession, stopWithError);
            connectionRef.current = connection;
            const remainingMs = await connection.open();
            if (remainingMs === null || attempt !== startAttempt.current) return false;
            setStartingAllowanceSeconds(Math.ceil(remainingMs / 1000));
            onSessionReady?.(connectedSession);
            return true;
        } catch (error) {
            if (attempt === startAttempt.current) {
                closeConnection();
                releaseMicrophone();
                onErrorRef.current?.(error instanceof Error ? error : new Error("Не удалось подключить звонок"));
                setState("error");
            }
            return false;
        }
    }, [onCallEnded, closeConnection, releaseMicrophone, stopTurn, isVoiceAvailable, preparePlayback, bundleId, modeId, companyContext, enableTurnControls, silenceMs, onSessionReady, onError, processSpeech]);

    const stopVoice = useCallback(() => {
        closeConnection();
        releaseMicrophone();
        stopTurn();
        setState("idle");
    }, [closeConnection, releaseMicrophone, stopTurn]);

    useEffect(() => {
        return () => {
            closeConnection();
            endpointerRef.current?.reset();
            speechClientRef.current?.stop();
            streamAbortRef.current?.abort();
        };
    }, [closeConnection]);

    return {
        turnMode,
        changeTurnMode,
        sendTurn,
        canInterrupt,
        interruptPlayback,
        pauseSeconds: silenceMs / 1000,
        state,
        currentTranscript,
        startingAllowanceSeconds,
        isVoiceAvailable,
        preparePlayback,
        startVoice,
        stopVoice,
        endSession,
    };
}
