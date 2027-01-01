"use client";


import { useParams, useRouter, useSearchParams } from "next/navigation";
import { useState, useEffect, useCallback, useRef } from "react";
import { withoutUnconfirmedTurn } from "@/features/voice/services/unconfirmed-turn";
import { useFinishDialog } from "@/features/dialog/hooks/use-finish-dialog";
import {
    useDialogBundles,
    useDialogModes,
    fetchDialogSession,
    type BuyerScenario,
    DialogFeedback,
} from "@/features/dialog/hooks/use-dialog";
import { VoiceTurnControls } from "@/features/voice/components/voice-turn-controls";
import { useVoice, VoicePipelineState } from "@/features/voice/hooks/use-voice";
import { useVoiceUsage } from "@/features/voice/hooks/use-voice-usage";
import { TimingConstants } from "@/shared/constants/timing-constants";
import { CallHaptics } from "@/features/voice/services/call-haptics";
import { describeCompletionError } from "@/features/dialog/services/completion-error-message";
import { FeedbackModal } from "@/features/dialog/components/feedback-modal";
import { Icon } from "@/shared/components/icon";
import { VoiceSignal } from "@/features/dialog/components/conversation-marks";
import { ConversationCover } from "@/features/dialog/components/conversation-cover";

function formatTime(seconds: number): string {
    const mins = Math.floor(seconds / 60);
    const secs = seconds % 60;
    return `${mins.toString().padStart(2, "0")}:${secs.toString().padStart(2, "0")}`;
}

type CallStatus = "idle" | "dialing" | "connected" | "ended";

interface SubtitleEntry {
    role: "user" | "assistant";
    text: string;
    /** True when the user barged in and cut this AI reply short. */
    interrupted?: boolean;
}

interface StateInfo {
    label: string;
    hint: string;
    ringColor: string;
    pulse: boolean;
}

function describeEndedCall(isCompleting: boolean, hasFeedback: boolean, hasAnalysisError: boolean): string {
    if (isCompleting) return "Готовим разбор…";
    if (hasAnalysisError) return "Не удалось подготовить разбор";
    if (hasFeedback) return "Разбор готов";
    return "Разбирать нечего — в этом звонке не было реплик";
}

function describePipeline(state: VoicePipelineState, callStatus: CallStatus, endedHint: string): StateInfo {
    if (callStatus === "idle") {
        return {
            label: "Готов к звонку",
            hint: "Нажмите «Позвонить», чтобы связаться с собеседником",
            ringColor: "var(--line-strong)",
            pulse: false,
        };
    }
    if (callStatus === "dialing" || state === "initializing") {
        return {
            label: "Соединение…",
            hint: "Звоним. Собеседник вот-вот возьмёт трубку",
            ringColor: "var(--primary)",
            pulse: true,
        };
    }
    if (callStatus === "ended") {
        return {
            label: "Звонок завершён",
            hint: endedHint,
            ringColor: "var(--line-strong)",
            pulse: false,
        };
    }
    switch (state) {
        case "listening":
            return {
                label: "На связи · слушаю",
                hint: "Микрофон включён",
                ringColor: "var(--success)",
                pulse: false,
            };
        case "speaking":
            return {
                label: "Слышу вас",
                hint: "Продолжайте, записываю вашу реплику",
                ringColor: "var(--success)",
                pulse: true,
            };
        case "processing":
            return {
                label: "Думаю…",
                hint: "Готовлю реплику собеседника",
                ringColor: "var(--amber)",
                pulse: true,
            };
        case "playing":
            return {
                label: "Собеседник говорит",
                hint: "Микрофон включится после ответа",
                ringColor: "var(--flame)",
                pulse: true,
            };
        case "error":
            return {
                label: "Проблема со связью",
                hint: "Попробуйте позвонить снова",
                ringColor: "var(--heart)",
                pulse: false,
            };
        default:
            return {
                label: "На линии",
                hint: "",
                ringColor: "var(--primary)",
                pulse: false,
            };
    }
}

export default function VoiceCallPage() {
    const { bundleId, modeId } = useParams<{ bundleId: string; modeId: string }>();
    const session = useSearchParams().get("session") || null;
    return <VoiceCall key={`${bundleId}/${modeId}/${session ?? ""}`} bundleId={bundleId} modeId={modeId} preStartedSessionId={session} />;
}

function VoiceCall({ bundleId, modeId, preStartedSessionId }: {
    bundleId: string;
    modeId: string;
    preStartedSessionId: string | null;
}) {
    const router = useRouter();
    const finishDialog = useFinishDialog();

    const { data: bundles } = useDialogBundles();
    const { data: modes } = useDialogModes(bundleId);
    const { data: usage, refetch: refetchUsage } = useVoiceUsage();

    const currentBundle = bundles?.find((bundle) => bundle.id === bundleId);
    const currentMode = modes?.find((mode) => mode.id === modeId);

    // Hidden bundles (custom scenario, company call) are absent from GET /dialog/bundles, so there
    // is no mode list to go back to; those land on the practice page instead.
    const backHref = bundles && !currentBundle ? "/dialog" : `/dialog/${bundleId}`;

    const [sessionId, setSessionId] = useState<string | null>(preStartedSessionId);
    const [scenario, setScenario] = useState<BuyerScenario | null>(null);
    const [personaTitle, setPersonaTitle] = useState<string>();
    const checkingSession = useRef(false);
    useEffect(() => {
        if (!preStartedSessionId) return;
        let cancelled = false;
        void fetchDialogSession(preStartedSessionId).then(saved => {
            if (!cancelled && saved.id === preStartedSessionId && saved.bundleId === bundleId && saved.modeId === modeId) {
                setScenario(saved.scenario ?? null);
                setPersonaTitle(saved.persona?.title);
            }
        }).catch(() => { /* The call button verifies the session again, including its current status. */ });
        return () => {
            cancelled = true;
            checkingSession.current = false;
        };
    }, [preStartedSessionId, bundleId, modeId]);
    const [callStatus, setCallStatus] = useState<CallStatus>("idle");
    const [feedback, setFeedback] = useState<DialogFeedback | null>(null);
    const [isCompleting, setIsCompleting] = useState(false);
    const [analysisError, setAnalysisError] = useState<string | null>(null);
    const [error, setError] = useState<string | null>(null);
    const [sessionTimer, setSessionTimer] = useState(0);
    const [subtitles, setSubtitles] = useState<SubtitleEntry[]>([]);
    // The pre-started scenario session has already been played out — only a new one can be called.
    const [isScenarioSpent, setIsScenarioSpent] = useState(false);

    const timerRef = useRef<NodeJS.Timeout | null>(null);
    const callHapticsRef = useRef<CallHaptics>(new CallHaptics());
    const previousCallStatusRef = useRef<CallStatus>("idle");
    const subtitleScrollRef = useRef<HTMLDivElement>(null);
    const callEndedRef = useRef(false);
    const isCompletingRef = useRef(false);

    useEffect(() => {
        if (callStatus === "connected") {
            timerRef.current = setInterval(() => {
                setSessionTimer((prev) => prev + 1);
            }, TimingConstants.oneSecondMs);
        } else if (timerRef.current) {
            clearInterval(timerRef.current);
            timerRef.current = null;
        }
        return () => {
            if (timerRef.current) {
                clearInterval(timerRef.current);
            }
        };
    }, [callStatus]);

    useEffect(() => {
        const previous = previousCallStatusRef.current;
        previousCallStatusRef.current = callStatus;

        if (callStatus === "connected" && previous === "dialing") {
            callHapticsRef.current.vibrateOnConnect();
        }
    }, [callStatus]);

    const handleVoiceError = useCallback((error: Error) => {
        setError(error.message);
        setTimeout(() => setError(null), TimingConstants.fiveSecondsMs);
    }, []);

    const handleVoiceSessionReady = useCallback((readySessionId: string) => {
        if (callEndedRef.current) return;
        setSessionId(readySessionId);
        setCallStatus("connected");
    }, []);

    const completeSession = useCallback(async (sessionToComplete: string) => {
        // A ref, not the `isCompleting` state: the hang-up and the AI's stop signal can land in
        // the same tick, and both would read a stale `false` from the state closure.
        if (isCompletingRef.current) return;
        isCompletingRef.current = true;
        setIsCompleting(true);
        setAnalysisError(null);
        try {
            const sessionFeedback = await finishDialog(sessionToComplete);
            if (sessionFeedback) {
                setFeedback(sessionFeedback);
            } else {
                setSessionId(null);
            }
        } catch (error) {
            setAnalysisError(describeCompletionError(error));
        } finally {
            isCompletingRef.current = false;
            setIsCompleting(false);
        }
    }, [finishDialog]);

    const handleTurnFailed = useCallback((text: string) => {
        setSubtitles(entries => withoutUnconfirmedTurn(entries, text));
    }, []);

    const handleTranscript = useCallback((transcript: string) => {
        setSubtitles((previous) => [...previous, { role: "user", text: transcript }]);
    }, []);

    const handleAiText = useCallback((textChunk: string) => {
        setSubtitles((previous) => {
            const last = previous[previous.length - 1];
            if (last?.role === "assistant" && !last.interrupted) {
                return [
                    ...previous.slice(0, -1),
                    { role: "assistant" as const, text: `${last.text} ${textChunk}`.trim() },
                ];
            }
            return [...previous, { role: "assistant", text: textChunk }];
        });
    }, []);

    const handleAiResponse = useCallback((_content: string, isStopSignal: boolean, replySessionId: string) => {
        if (!isStopSignal || callEndedRef.current) return;

        callEndedRef.current = true;
        setCallStatus("ended");
        refetchUsage();
        completeSession(replySessionId);
    }, [completeSession, refetchUsage]);

    const {
        startingAllowanceSeconds,
        state: voiceState,
        turnMode, changeTurnMode, sendTurn, pauseSeconds,
        canInterrupt, interruptPlayback,
        currentTranscript,
        isVoiceAvailable,
        preparePlayback,
        startVoice,
        stopVoice,
        endSession,
    } = useVoice({
        enableTurnControls: true,
        sessionId,
        modeVoiceEnabled: currentMode?.voiceEnabled ?? false,
        bundleId,
        modeId,
        onSessionReady: handleVoiceSessionReady,
        onCallEnded: (id) => {
            callEndedRef.current = true;
            setCallStatus("ended");
            void refetchUsage();
            void completeSession(id);
        },
        onTranscript: handleTranscript,
        onTurnFailed: handleTurnFailed,
        onAiText: handleAiText,
        onAiResponse: handleAiResponse,
        onError: handleVoiceError,
    });

    const handleInterrupt = () => {
        if (callEndedRef.current || !interruptPlayback()) return;
        setSubtitles((entries) => {
            const last = entries[entries.length - 1];
            if (last?.role !== "assistant" || last.interrupted) return entries;
            return [...entries.slice(0, -1), { ...last, interrupted: true }];
        });
    };

    useEffect(() => {
        const container = subtitleScrollRef.current;
        if (container) {
            container.scrollTop = container.scrollHeight;
        }
    }, [subtitles, currentTranscript]);

    const handlePickUp = useCallback(async () => {
        if (callStatus !== "idle" && callStatus !== "ended") return;

        // A pre-started session is single-use: it carries scenario text this page never sees, so it
        // cannot be recreated here, and calling on a finished one used to produce a persona that
        // never said a word (the backend refuses the turn, the stream comes back empty).
        if (preStartedSessionId) {
            if (checkingSession.current) return;
            checkingSession.current = true;
            if (!await preparePlayback() || !checkingSession.current) {
                checkingSession.current = false;
                return;
            }
            const preStartedSession = await fetchDialogSession(preStartedSessionId).catch(() => null);
            if (!checkingSession.current) return;
            checkingSession.current = false;
            if (!preStartedSession || preStartedSession.id !== preStartedSessionId
                || preStartedSession.bundleId !== bundleId || preStartedSession.modeId !== modeId) {
                setError("Не удалось открыть разговор. Вернитесь в практику или попробуйте ещё раз.");
                return;
            }
            if (preStartedSession.status !== "active" || preStartedSession.messages?.at(-1)?.isStopSignal) {
                setIsScenarioSpent(true);
                setError("Этот сценарий уже отыгран. Создайте новый, чтобы позвонить снова");
                return;
            }
        }

        setCallStatus("dialing");
        setError(null);
        setAnalysisError(null);
        setSessionTimer(0);
        setFeedback(null);
        setSubtitles([]);
        // Without this the previous call's "the call is over" latch would swallow the new
        // session and the call would hang on "dialing" forever.
        callEndedRef.current = false;
        if (callStatus === "ended") {
            setSessionId(null);
        }
        try {
            if (await startVoice() === false) setCallStatus("idle");
        } catch {
            setCallStatus("idle");
        }
    }, [callStatus, preStartedSessionId, bundleId, modeId, preparePlayback, startVoice]);

    const handleHangUp = useCallback(() => {
        if (callStatus !== "connected" && callStatus !== "dialing") return;
        callEndedRef.current = true;
        setCallStatus("ended");
        stopVoice();
        // The conversation is over, not just the microphone: drop the session so «Позвонить снова»
        // starts a fresh one instead of a completed one the backend refuses.
        endSession();
        refetchUsage();
        if (sessionId) {
            completeSession(sessionId);
        }
    }, [callStatus, stopVoice, endSession, refetchUsage, sessionId, completeSession]);

    const handleRetryAnalysis = useCallback(() => {
        if (sessionId) completeSession(sessionId);
    }, [sessionId, completeSession]);

    const handleClose = useCallback(() => {
        checkingSession.current = false;
        stopVoice();
        endSession();
        if ((callStatus === "connected" || callStatus === "dialing") && sessionId) {
            finishDialog(sessionId).catch(() => {});
        }
        router.push(backHref);
    }, [stopVoice, endSession, callStatus, sessionId, finishDialog, router, backHref]);

    const handleCloseFeedback = useCallback(() => {
        // A pre-started session carries context this page cannot recreate, so "call again" would
        // silently start a context-free conversation. Send the user back to start a new one properly.
        if (preStartedSessionId) {
            router.push(backHref);
            return;
        }

        setFeedback(null);
        setSessionId(null);
        setSessionTimer(0);
        setCallStatus("idle");
    }, [preStartedSessionId, router, backHref]);

    // A scenario session is played once. After that (or if it was already spent when we got here)
    // the only honest next step is going back to start a new scenario — dialling again would
    // create a session with no scenario attached, which the backend rejects outright.
    const mustReturnForNewScenario = !!preStartedSessionId && (isScenarioSpent || callStatus === "ended");
    const canRetryAnalysis = callStatus === "ended" && !!analysisError && !isCompleting && !!sessionId;
    const info = describePipeline(
        voiceState,
        callStatus,
        describeEndedCall(isCompleting, !!feedback, !!analysisError),

    );
    const isCallActive = callStatus === "connected" || callStatus === "dialing";

    if (!isVoiceAvailable && currentMode) {
        return (
            <div className="voice">
                <div className="row center grow" style={{ padding: 40 }}>
                    <div className="card fade-up" style={{ maxWidth: 460, width: "100%", textAlign: "center", padding: 40 }}>
                        <span className="itile heart" style={{ width: 72, height: 72, margin: "0 auto 20px" }}>
                            <Icon name="mic" size="lg" />
                        </span>
                        <h1 className="h3" style={{ marginBottom: 8 }}>Голосовой режим недоступен</h1>
                        <p className="small" style={{ marginBottom: 24 }}>
                            Этот сценарий не поддерживает звонки, либо ваш браузер не распознаёт речь.
                            Попробуйте Chrome или Edge на компьютере.
                        </p>
                        <button className="btn btn-dark" onClick={handleClose}>
                            Назад
                        </button>
                    </div>
                </div>
            </div>
        );
    }

    return (
        <div className="voice" data-call-status={callStatus} data-voice-state={voiceState}>
            {/* Top bar */}
            <div className="voice-top">
                <button className="back-link plain" onClick={handleClose} aria-label="Назад к сценариям">
                    <Icon name="chevron-left" size="sm" />
                    Сценарии
                </button>

                {/* Center: status dot + mono status label / live timer */}
                <div
                    className="voice-status"
                    style={{ color: callStatus === "connected" ? "var(--success)" : "var(--ink-2)" }}
                >
                    <span
                        className={"vdot" + (callStatus === "connected" ? " live" : "")}
                        style={{ background: callStatus === "connected" ? "var(--success)" : "var(--ink-4)" }}
                    />
                    <span className="num">
                        {callStatus === "idle"      && "ОЖИДАНИЕ"}
                        {callStatus === "dialing"   && "ЗВОНИМ"}
                        {callStatus === "connected" && formatTime(sessionTimer)}
                        {callStatus === "ended"     && "ЗАВЕРШЁН"}
                    </span>
                </div>

                {/* Right: voice quota */}
                <div style={{ minWidth: 0, flex: "none", display: "flex", justifyContent: "flex-end" }}>
                    {usage && <span className="voice-quota num">
                        {usage.accountLimitSeconds === 0 ? "Без лимита" : <>Осталось {formatTime(
                            callStatus === "connected" && startingAllowanceSeconds != null
                                ? Math.max(0, startingAllowanceSeconds - sessionTimer) : usage.accountRemainingSeconds
                        )}</>}
                    </span>}
                </div>
            </div>

            {/* Call stage */}
            <main className="voice-stage">
                <ConversationCover variant="voice" title={scenario?.title ?? currentMode?.title ?? "Собеседник"}
                    description={scenario
                        ? [personaTitle && `Психотип · ${personaTitle}.`, scenario.brief, scenario.goal].filter(Boolean).join(" ")
                        : currentMode?.description} compact={isCallActive} />
                {callStatus !== "ended" && (
                    <VoiceTurnControls mode={turnMode} onChange={changeTurnMode} onSend={sendTurn}
                        onInterrupt={canInterrupt ? handleInterrupt : undefined}
                        pauseSeconds={pauseSeconds} active={callStatus === "connected"}
                        canSend={!!currentTranscript.trim() && (voiceState === "speaking" || voiceState === "listening")} />
                )}
                {(subtitles.length > 0 || (isCallActive && currentTranscript)) && (
                    <div className="transcript" ref={subtitleScrollRef}>
                        {subtitles.map((entry, index) => (
                            <div
                                key={index}
                                className={
                                    "tr-bubble " +
                                    (entry.role === "user" ? "user" : "ai") +
                                    (entry.interrupted ? " interrupted" : "")
                                }
                            >
                                <span className="tr-role">
                                    {entry.role === "user" ? "Вы" : (scenario ? "Клиент" : (currentMode?.title ?? "Собеседник"))}
                                    {entry.interrupted && (
                                        <span className="ml-1.5 text-ink-2">· озвучка прервана</span>
                                    )}
                                </span>
                                <p>{entry.text}</p>
                            </div>
                        ))}
                        {/* Interim line — what the recognizer hears before the phrase is committed */}
                        {isCallActive && currentTranscript && (voiceState === "speaking" || voiceState === "listening") && (
                            <div className="tr-bubble user interim">
                                <span className="tr-role">Вы</span>
                                <p>{currentTranscript}</p>
                            </div>
                        )}
                    </div>
                )}

                {(error || analysisError) && (
                    <span
                        className="badge"
                        role="alert"
                        style={{ background: "var(--heart-soft)", color: "var(--heart)", padding: "10px 16px", fontSize: 13, borderRadius: "var(--r-xs)", display: "inline-flex", alignItems: "center", gap: 6 }}
                    >
                        <Icon name="warning" size="sm" />
                        {error ?? analysisError}
                    </span>
                )}

                {/* Completing spinner */}
                {isCompleting && (
                    <div className="row gap-2 small" style={{ marginTop: 10, color: "var(--ink-3)" }}>
                        <span
                            style={{
                                width: 14, height: 14, borderRadius: "50%",
                                border: "2px solid var(--primary)", borderTopColor: "transparent",
                                animation: "spin 0.8s linear infinite", display: "inline-block", flex: "none",
                            }}
                        />
                        Готовим разбор…
                    </div>
                )}
            </main>

            {/* Call controls footer */}
            <div className="voice-foot">
                <div className="voice-readout" role="status">
                    <div className="state-pill">
                        <span
                            className={"pdot" + (info.pulse ? " live" : "")}
                            style={{ background: info.ringColor }}
                        />
                        {info.label}
                    </div>
                    <p className="voice-hint">
                        {callStatus === "connected" && canInterrupt
                            ? "Нажмите «Перебить», чтобы включить микрофон"
                            : info.hint}
                    </p>
                </div>
                {canRetryAnalysis && (
                    <button className="btn btn-dark btn-lg voice-cta" onClick={handleRetryAnalysis}>
                        <Icon name="warning" size="md" />
                        Повторить разбор
                    </button>
                )}

                {!isCallActive && !feedback && mustReturnForNewScenario && (
                    <button
                        className="btn btn-primary btn-lg voice-cta"
                        onClick={() => router.push(backHref)}
                        disabled={isCompleting}
                        style={isCompleting ? { opacity: 0.5, cursor: "not-allowed" } : undefined}
                    >
                        К сценариям
                    </button>
                )}

                {!isCallActive && !feedback && !mustReturnForNewScenario && (
                    <button
                        className="btn btn-success btn-lg voice-cta"
                        onClick={handlePickUp}
                        disabled={isCompleting || usage?.accountRemainingSeconds === 0}
                        aria-label="Позвонить"
                        style={isCompleting ? { opacity: 0.5, cursor: "not-allowed" } : undefined}
                    >
                        <VoiceSignal small />
                        {callStatus === "ended" ? "Позвонить снова" : "Позвонить"}
                    </button>
                )}

                {isCallActive && (
                    <button className="btn btn-danger btn-lg voice-cta" onClick={handleHangUp} aria-label="Завершить звонок">
                        <Icon name="phone" size="md" style={{ transform: "rotate(135deg)" }} />
                        Завершить
                    </button>
                )}

                {feedback && (
                    <button className="btn btn-primary btn-lg voice-cta" onClick={handleCloseFeedback}>
                        Закрыть разбор
                    </button>
                )}
            </div>

            {feedback && <FeedbackModal feedback={feedback} onClose={handleCloseFeedback} sessionId={sessionId} />}
        </div>
    );
}
