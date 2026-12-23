"use client";


import { useParams, useRouter, useSearchParams } from "next/navigation";
import { useState, useEffect, useRef, useCallback } from "react";
import { withoutUnconfirmedTurn } from "@/features/voice/services/unconfirmed-turn";
import { useFinishDialog } from "@/features/dialog/hooks/use-finish-dialog";
import {
    useDialogBundles,
    useDialogModes,
    useDialogSessions,
    fetchDialogSession,
    type BuyerScenario,
    type BuyerLevel,
    DialogMessage,
    DialogFeedback,
    startDialogSession,
    sendDialogMessage,
    deleteDialogSession,
} from "@/features/dialog/hooks/use-dialog";
import { useVoice } from "@/features/voice/hooks/use-voice";
import { buyerLevelTitle } from "@/features/dialog/components/buyer-level";
import { TimingConstants } from "@/shared/constants/timing-constants";
import { ChatMessage } from "@/features/dialog/components/chat-message";
import { DialogueMark } from "@/features/dialog/components/conversation-marks";
import { ConversationCover } from "@/features/dialog/components/conversation-cover";
import { ChatInput } from "@/features/dialog/components/chat-input";
import { FeedbackModal } from "@/features/dialog/components/feedback-modal";
import { SessionHistorySidebar } from "@/features/dialog/components/session-history-sidebar";
import { VoiceTurnControls } from "@/features/voice/components/voice-turn-controls";
import { VoiceMicButton } from "@/features/voice/components/voice-mic-button";
import { Icon } from "@/shared/components/icon";

function formatTime(seconds: number): string {
    const mins = Math.floor(seconds / 60);
    const secs = seconds % 60;
    return `${mins.toString().padStart(2, "0")}:${secs.toString().padStart(2, "0")}`;
}

export default function ChatPage() {
    const params = useParams();
    const router = useRouter();
    const searchParams = useSearchParams();
    const finishDialog = useFinishDialog();
    const bundleId = params.bundleId as string;
    const modeId = params.modeId as string;
    const chatMode = searchParams.get("mode") || "text";
    const initialSessionId = searchParams.get("session");
    const openPlan = searchParams.get("plan") === "1";

    const { data: bundles } = useDialogBundles();
    const { data: modes } = useDialogModes(bundleId);
    const { data: allSessions, refetch: refetchSessions } = useDialogSessions();

    const currentBundle = bundles?.find((bundle) => bundle.id === bundleId);
    const currentMode = modes?.find((mode) => mode.id === modeId);

    const [sessionId, setSessionId] = useState<string | null>(null);
    const [scenario, setScenario] = useState<BuyerScenario | null>(null);
    const [personaTitle, setPersonaTitle] = useState<string>();
    const [difficulty, setDifficulty] = useState<BuyerLevel | null>(null);
    const selection = useRef(0);
    const needsBrief = !!scenario || currentMode?.key === "custom-scenario" || currentMode?.key === "company-call"
        || (!!initialSessionId && !!bundles && !currentBundle);
    const [messages, setMessages] = useState<DialogMessage[]>([]);
    const [isLoading, setIsLoading] = useState(true);
    const [isSending, setIsSending] = useState(false);
    const [isCompleting, setIsCompleting] = useState(false);
    const [error, setError] = useState<string | null>(null);
    const [feedback, setFeedback] = useState<DialogFeedback | null>(null);
    const [isEnded, setIsEnded] = useState(false);
    const [showSidebar, setShowSidebar] = useState(true);
    // Below the mobile breakpoint the sidebar is an overlay drawer, so it needs its own
    // state: `showSidebar` starts open (correct for the desktop column) but the drawer
    // must start closed. The one toggle button drives both; CSS decides which applies.
    const [mobileSidebarOpen, setMobileSidebarOpen] = useState(false);
    const [isInitialized, setIsInitialized] = useState(false);
    const [voiceError, setVoiceError] = useState<string | null>(null);
    const [sessionTimer, setSessionTimer] = useState(0);

    const messagesEndRef = useRef<HTMLDivElement>(null);
    const timerRef = useRef<NodeJS.Timeout | null>(null);

    useEffect(() => {
        if (sessionId && !isEnded && !feedback) {
            timerRef.current = setInterval(() => {
                setSessionTimer((prev) => prev + 1);
            }, TimingConstants.oneSecondMs);
        } else {
            if (timerRef.current) {
                clearInterval(timerRef.current);
                timerRef.current = null;
            }
        }
        return () => {
            if (timerRef.current) {
                clearInterval(timerRef.current);
            }
        };
    }, [sessionId, isEnded, feedback]);

    useEffect(() => {
        if (sessionId) {
            setSessionTimer(0);
        }
    }, [sessionId]);

    const scrollToBottom = () => {
        messagesEndRef.current?.scrollIntoView({ behavior: "smooth" });
    };

    useEffect(() => {
        scrollToBottom();
    }, [messages]);

    const filteredSessions = allSessions?.filter(
        (session) => session.bundleId === bundleId && session.modeId === modeId
    ) ?? [];

    // Deliberately does not call POST /dialog/sessions. A session used to be created here the
    // moment the composer opened, which persisted a 0-message row forever whenever the user
    // looked at the screen and left without typing anything (docs/AUDIT_PROD.md A-11). The
    // backend never seeds a session with messages, so there was nothing for this to load —
    // `handleSendMessage` already lazily starts the session on the first real message, and
    // voice mode does the same in `useVoice`'s `startVoice`. This just resets local UI state
    // to the empty-composer view and lets one of those two create the session for real.
    const initializeNewSession = () => {
        selection.current++;
        setScenario(null);
        setPersonaTitle(undefined);
        setDifficulty(null);
        setError(null);
        setFeedback(null);
        setIsEnded(false);
        setSessionId(null);
        setMessages([]);
        setIsLoading(false);
    };

    useEffect(() => {
        if (isInitialized || (!initialSessionId && allSessions === undefined)) return;

        const existingSessions = (allSessions ?? []).filter(
            (session) => session.bundleId === bundleId && session.modeId === modeId
        );

        if (initialSessionId) {
            // A newly created session can be newer than the cached sidebar list.
            handleSessionClick(initialSessionId);
        } else if (existingSessions.length === 0) {
            initializeNewSession();
        } else {
            setIsLoading(false);
        }
        setIsInitialized(true);
    // eslint-disable-next-line react-hooks/exhaustive-deps
    }, [bundleId, modeId, initialSessionId, allSessions, isInitialized]);

    const handleSendMessage = async (content: string): Promise<boolean> => {
        if (isSending || isLoading || isCompleting || isEnded || (!sessionId && needsBrief)) return false;

        const request = selection.current;
        let currentSessionId = sessionId;

        if (!currentSessionId) {
            try {
                setIsLoading(true);
                setError(null);
                const session = await startDialogSession(bundleId, modeId);
                if (request !== selection.current) return false;
                currentSessionId = session.id;
                setSessionId(session.id);
                setMessages([]);
                refetchSessions();
            } catch (sessionError) {
                if (request !== selection.current) return false;
                setError(sessionError instanceof Error ? sessionError.message : "Ошибка запуска сессии");
                return false;
            } finally {
                if (request === selection.current) setIsLoading(false);
            }
        }

        const userMessage: DialogMessage = {
            role: "user",
            content,
            timestamp: new Date().toISOString(),
            isStopSignal: false,
        };

        setMessages((previousMessages) => [...previousMessages, userMessage]);
        setIsSending(true);
        setError(null);

        try {
            const aiMessage = await sendDialogMessage(currentSessionId, content);
            if (request !== selection.current) return true;
            setMessages((previousMessages) => [...previousMessages, aiMessage]);

            if (aiMessage.isStopSignal) {
                setIsEnded(true);
                autoCompleteSession(currentSessionId);
            }
            return true;
        } catch (sendError) {
            if (request !== selection.current) return false;
            // The server never saw this turn — roll back the optimistic bubble instead of
            // leaving a reply on screen that diverges from the transcript it will grade
            // (docs/AUDIT_SILENT_WRITES.md W-5). Remove `userMessage` by identity rather than
            // slicing off the last element, since the voice path can append its own messages
            // to this same array while this send is in flight (R-14).
            setMessages((previousMessages) => previousMessages.filter((message) => message !== userMessage));
            setError(sendError instanceof Error ? sendError.message : "Ошибка отправки");
            return false;
        } finally {
            setIsSending(false);
        }
    };

    const autoCompleteSession = async (sid: string) => {
        if (isCompleting) return;
        const request = selection.current;
        setIsCompleting(true);
        setError(null);
        try {
            const sessionFeedback = await finishDialog(sid);
            if (request !== selection.current) return;
            if (!sessionFeedback) {
                setSessionId(null);
                setMessages([]);
                setIsEnded(false);
                if (needsBrief) router.push("/dialog");
                return;
            }
            setFeedback(sessionFeedback);
        } catch (completeError) {
            if (request !== selection.current) return;
            setError(completeError instanceof Error ? completeError.message : "Ошибка завершения");
        } finally {
            setIsCompleting(false);
        }
    };

    const handleCloseFeedback = () => {
        setFeedback(null);
        if (!isSessionCompleted && needsBrief) {
            router.push("/dialog");
            return;
        }
        if (!isSessionCompleted) {
            setSessionId(null);
            setMessages([]);
            setIsEnded(false);
        }
    };

    const handleClose = () => {
        router.push("/dialog");
    };

    const handleEndSession = () => {
        if (sessionId && !isEnded && !isSending) {
            setIsEnded(true);
            autoCompleteSession(sessionId);
        }
    };

    const [isSessionCompleted, setIsSessionCompleted] = useState(false);
    const [sessionFeedbackData, setSessionFeedbackData] = useState<DialogFeedback | null>(null);

    const handleSessionClick = async (clickedSessionId: string) => {
        const request = ++selection.current;
        setSessionId(null);
        setScenario(null);
        setPersonaTitle(undefined);
        setDifficulty(null);
        setMessages([]);
        setIsLoading(true);
        setError(null);
        setFeedback(null);
        setIsEnded(false);
        setIsSessionCompleted(false);
        setSessionFeedbackData(null);

        try {
            const session = await fetchDialogSession(clickedSessionId);
            if (request !== selection.current) return;
            if (session.bundleId !== bundleId || session.modeId !== modeId) {
                setError("Этот разговор относится к другому режиму тренировки.");
                return;
            }

            setSessionId(session.id);
            setScenario(session.scenario ?? null);
            setPersonaTitle(session.persona?.title);
            setDifficulty(session.difficulty ?? null);
            setMessages(session.messages);

            if (session.status !== "active") {
                setIsSessionCompleted(true);
                const stored = session.feedback ? { ...session.feedback, xpEarned: session.xpEarned } : null;
                setSessionFeedbackData(stored);
                if (openPlan && clickedSessionId === initialSessionId) setFeedback(stored);
                setIsEnded(true);
            } else if (session.messages.some((message) => message.isStopSignal)) {
                setIsEnded(true);
            }
        } catch {
            if (request === selection.current) setError("Не удалось открыть разговор. Вернитесь в практику и повторите попытку.");
        } finally {
            if (request === selection.current) setIsLoading(false);
        }
    };

    const handleShowFeedback = () => {
        if (sessionFeedbackData) {
            setFeedback(sessionFeedbackData);
        }
    };

    const handleNewChat = () => {
        if (needsBrief) {
            router.push("/dialog");
            return;
        }
        setIsSessionCompleted(false);
        setSessionFeedbackData(null);
        initializeNewSession();
    };

    const handleDeleteSession = async (deleteSessionId: string) => {
        try {
            await deleteDialogSession(deleteSessionId);
            refetchSessions();

            if (sessionId === deleteSessionId && needsBrief) {
                router.push("/dialog");
                return;
            }
            if (sessionId === deleteSessionId) {
                setSessionId(null);
                setMessages([]);
                setFeedback(null);
                setIsEnded(false);
                setIsSessionCompleted(false);
                setSessionFeedbackData(null);
            }
        } catch (deleteError) {
            setError(deleteError instanceof Error ? deleteError.message : "Ошибка удаления");
        }
    };

    const handleTurnFailed = useCallback((text: string) => {
        setMessages(entries => withoutUnconfirmedTurn(entries, text));
    }, []);

    const handleVoiceTranscript = useCallback((transcript: string) => {
        const userMessage: DialogMessage = {
            role: "user",
            content: transcript,
            timestamp: new Date().toISOString(),
            isStopSignal: false,
        };
        setMessages((prev) => [...prev, userMessage]);
    }, []);

    const handleVoiceAiResponse = (content: string, isStopSignal: boolean, replySessionId: string) => {
        const aiMessage: DialogMessage = {
            role: "assistant",
            content,
            timestamp: new Date().toISOString(),
            isStopSignal,
        };
        setMessages((prev) => [...prev, aiMessage]);

        if (isStopSignal) {
            setIsEnded(true);
            autoCompleteSession(replySessionId);
        }
    };

    const handleVoiceError = useCallback((error: Error) => {
        setVoiceError(error.message);
        setTimeout(() => setVoiceError(null), TimingConstants.fiveSecondsMs);
    }, []);

    const handleVoiceSessionReady = useCallback((readySessionId: string) => {
        // Also fires when voice reuses the session this page is already showing — only a
        // genuinely new session may wipe the transcript.
        if (readySessionId === sessionId) return;
        setSessionId(readySessionId);
        setMessages([]);
        refetchSessions();
    }, [sessionId, refetchSessions]);

    const {
        state: voiceState,
        turnMode, changeTurnMode, sendTurn, pauseSeconds, canInterrupt, interruptPlayback,
        currentTranscript,
        isVoiceAvailable,
        startVoice,
        stopVoice,
    } = useVoice({
        enableTurnControls: chatMode === "voice",
        sessionId,
        modeVoiceEnabled: chatMode === "voice" && (currentMode?.voiceEnabled ?? false),
        bundleId,
        modeId,
        onSessionReady: handleVoiceSessionReady,
        onTranscript: handleVoiceTranscript,
        onTurnFailed: handleTurnFailed,
        onAiResponse: handleVoiceAiResponse,
        onError: handleVoiceError,
    });

    const isVoiceMode = chatMode === "voice" && currentMode?.voiceEnabled && isVoiceAvailable;

    if (isLoading && !sessionId) {
        return (
            <div className="chat-screen" style={showSidebar ? undefined : { gridTemplateColumns: "1fr" }}>
                <SessionHistorySidebar
                    mobileOpen={mobileSidebarOpen}
                    desktopHidden={!showSidebar}
                    onMobileClose={() => setMobileSidebarOpen(false)}
                    sessions={filteredSessions}
                    currentSessionId={null}
                    onSessionClick={handleSessionClick}
                    onNewChat={handleNewChat}
                    onDeleteSession={handleDeleteSession}
                    onClose={handleClose}
                />
                <main className="dc-main">
                    <div className="dc-head">
                        <span className="dc-head-title">Загрузка...</span>
                    </div>
                    <div className="row center grow">
                        <div style={{ width: 36, height: 36, borderRadius: "50%", border: "3px solid var(--primary)", borderTopColor: "transparent", animation: "spin 0.8s linear infinite" }} />
                    </div>
                </main>
            </div>
        );
    }

    if (error && !sessionId) {
        return (
            <div className="chat-screen" style={showSidebar ? undefined : { gridTemplateColumns: "1fr" }}>
                <SessionHistorySidebar
                    mobileOpen={mobileSidebarOpen}
                    desktopHidden={!showSidebar}
                    onMobileClose={() => setMobileSidebarOpen(false)}
                    sessions={filteredSessions}
                    currentSessionId={null}
                    onSessionClick={handleSessionClick}
                    onNewChat={handleNewChat}
                    onDeleteSession={handleDeleteSession}
                    onClose={handleClose}
                />
                <main className="dc-main">
                    <div className="dc-head">
                        <span className="dc-head-title">Ошибка</span>
                    </div>
                    <div className="col center grow" style={{ padding: 16 }}>
                        <div className="empty" style={{ padding: "20px 0 0" }}>
                            <div className="ic" style={{ background: "var(--heart-soft)", color: "var(--heart)" }}>
                                <Icon name="warning" size="xl" />
                            </div>
                            <p className="body" style={{ color: "var(--heart)", fontWeight: 600, marginBottom: 20 }}>{error}</p>
                            <button className="btn btn-outline" onClick={handleClose}>
                                Назад
                            </button>
                        </div>
                    </div>
                </main>
            </div>
        );
    }

    return (
        <div className="chat-screen" style={showSidebar ? undefined : { gridTemplateColumns: "1fr" }}>
            <SessionHistorySidebar
                mobileOpen={mobileSidebarOpen}
                desktopHidden={!showSidebar}
                onMobileClose={() => setMobileSidebarOpen(false)}
                sessions={filteredSessions}
                currentSessionId={sessionId}
                onSessionClick={handleSessionClick}
                onNewChat={handleNewChat}
                onDeleteSession={handleDeleteSession}
                onClose={handleClose}
            />

            <main className="dc-main">
                {/* Header */}
                <div className="dc-head">
                    <button
                        className="icon-btn"
                        onClick={() => {
                            setShowSidebar((open) => !open);
                            setMobileSidebarOpen((open) => !open);
                        }}
                        aria-label="История диалогов"
                        style={{ flex: "none" }}
                    >
                        <Icon name="grid" size="md" />
                    </button>

                    <span className="dc-signature" aria-hidden="true">
                        <DialogueMark />
                    </span>
                    <div className="dc-context min-w-0 flex-1">
                        <div className="dc-head-title">
                            {scenario?.title || currentMode?.title || "ИИ-собеседник"}
                        </div>
                        <div className="dc-head-sub">
                            {scenario?.industry || currentBundle?.title || "Практика диалогов"} · {isVoiceMode ? "Звонок" : "Чат"}
                            {difficulty && ` · ${buyerLevelTitle(difficulty)}`}
                        </div>
                    </div>

                    <div className="dc-tools">
                        {/* Timer */}
                        {sessionId && (
                            <span className="chip num" style={{ flex: "none", fontFamily: "var(--font-mono)", fontSize: 12 }}>
                                <Icon name="clock" size="sm" />
                                {formatTime(sessionTimer)}
                            </span>
                        )}

                        {/* End session button */}
                        {sessionId && !isEnded && !feedback && (
                            <button
                                className="btn btn-sm"
                                onClick={handleEndSession}
                                disabled={isSending}
                                style={{ background: "var(--heart-soft)", color: "var(--heart)", flex: "none", borderColor: "transparent" }}
                            >
                                <Icon name="close" size="sm" />
                                Завершить
                            </button>
                        )}
                    </div>
                    <button className="icon-btn" onClick={handleClose} aria-label="Закрыть" style={{ flex: "none" }}>
                        <Icon name="close" size="md" />
                    </button>
                </div>

                {/* Status bar */}
                {(isSending || isCompleting || voiceState !== "idle") && (
                    <div className="dc-status-bar" role="status" aria-live="polite">
                        {isCompleting && (
                            <>
                                <span style={{ width: 14, height: 14, border: "2px solid var(--primary)", borderTopColor: "transparent", borderRadius: "50%", animation: "spin 0.8s linear infinite", display: "inline-block", flex: "none" }} />
                                Формирую обратную связь...
                            </>
                        )}
                        {isSending && !isCompleting && (
                            <>
                                <span style={{ width: 14, height: 14, border: "2px solid var(--primary)", borderTopColor: "transparent", borderRadius: "50%", animation: "spin 0.8s linear infinite", display: "inline-block", flex: "none" }} />
                                ИИ думает...
                            </>
                        )}
                        {!isSending && !isCompleting && voiceState === "listening" && "Слушаю..."}
                        {!isSending && !isCompleting && voiceState === "speaking" && "Говори..."}
                        {!isSending && !isCompleting && voiceState === "processing" && "Обрабатываю речь..."}
                        {!isSending && !isCompleting && voiceState === "playing" && "ИИ отвечает..."}
                    </div>
                )}

                {/* Messages area */}
                <div className="dc-thread">
                    <div className="dc-thread-inner">
                        {scenario && (
                            <details open={messages.length === 0} className="rounded-2xl border border-line bg-surface p-4 text-sm leading-relaxed text-ink-2">
                                <summary className="cursor-pointer font-bold text-ink">Ситуация и цель разговора</summary>
                                {personaTitle && <p className="mt-2 font-semibold">Психотип · {personaTitle}</p>}
                                <p className="mt-2">{scenario.brief}</p>
                                <p className="mt-2 font-semibold">{scenario.goal}</p>
                            </details>
                        )}
                        {!scenario && messages.length === 0 && !isEnded && <ConversationCover variant="chat" description={currentMode?.description} />}

                        {messages.map((message, messageIndex) => (
                            <ChatMessage key={messageIndex} message={message} />
                        ))}

                        {isSending && (
                            <div className="dc-msg ai">
                                <span className="dc-avatar" aria-hidden="true">
                                    <DialogueMark />
                                </span>
                                <div className="dc-bubble-wrap">
                                    <div className="dc-bubble typing">
                                        <span />
                                        <span />
                                        <span />
                                    </div>
                                </div>
                            </div>
                        )}

                        {error && sessionId && (
                            <div className="row center">
                                <span className="badge" style={{ background: "var(--heart-soft)", color: "var(--heart)", padding: "8px 16px", fontSize: 13, borderRadius: "var(--r-xs)" }}>
                                    <Icon name="warning" size="sm" />
                                    {error}
                                </span>
                            </div>
                        )}

                        <div ref={messagesEndRef} />
                    </div>
                </div>

                {/* Input area */}
                <div className="dc-input">
                    {voiceError && (
                        <div className="row center gap-2 small" style={{ color: "var(--heart)" }}>
                            <Icon name="warning" size="sm" />
                            {voiceError}
                        </div>
                    )}

                    {currentTranscript && (
                        <div className="dc-interim">
                            «{currentTranscript}»
                        </div>
                    )}

                    {isEnded && !isSessionCompleted && !feedback && !isCompleting && sessionId && (
                        <button className="btn btn-dark btn-block" onClick={() => autoCompleteSession(sessionId)}>
                            Получить разбор
                        </button>
                    )}

                    {isSessionCompleted && sessionFeedbackData && !feedback && (
                        <button className="btn btn-dark btn-block" onClick={handleShowFeedback}>
                            <Icon name="book" size="sm" />
                            Показать обратную связь
                        </button>
                    )}

                    {/* Voice mode controls */}
                    {isVoiceMode && !isEnded && !feedback ? (
                        <div className="col center gap-4">
                            <VoiceTurnControls mode={turnMode} onChange={changeTurnMode} onSend={sendTurn}
                                onInterrupt={canInterrupt ? interruptPlayback : undefined}
                                pauseSeconds={pauseSeconds} active={voiceState !== "idle" && voiceState !== "error"}
                                canSend={!!currentTranscript.trim() && (voiceState === "speaking" || voiceState === "listening")} />
                            <VoiceMicButton
                                state={voiceState}
                                isAvailable={isVoiceAvailable}
                                onStart={startVoice}
                                onStop={stopVoice}
                            />
                        </div>
                    ) : (
                        /* Text mode input */
                        <ChatInput
                            onSend={handleSendMessage}
                            disabled={isSending || isCompleting || isEnded || !!feedback || (!sessionId && needsBrief)}
                            ended={isEnded || !!feedback}
                        />
                    )}
                </div>
            </main>

            {feedback && (
                <FeedbackModal feedback={feedback} onClose={handleCloseFeedback} sessionId={sessionId} />
            )}
        </div>
    );
}
