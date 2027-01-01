import { useQuery } from "@tanstack/react-query";
import { ApiError, apiClient, RequestTimeoutError } from "@/shared/api/api-client";

export interface DialogBundle {
    id: string;
    skillId: string;
    skillSlug: string;
    skillTitle: string;
    title: string;
    description: string;
    iconEmoji: string;
    sortOrder: number;
    isActive: boolean;
}

export interface DialogMode {
    id: string;
    bundleId: string;
    key: string;
    title: string;
    description: string;
    sortOrder: number;
    isActive: boolean;
    voiceEnabled: boolean;
}

export interface DialogMessage {
    role: "assistant" | "user";
    content: string;
    timestamp: string;
    isStopSignal: boolean;
}

export type BuyerLevel = "novice" | "standard" | "advanced" | "expert" | "professional";

export interface BuyerScenario {
    id: string;
    title: string;
    industry: string;
    brief: string;
    goal: string;
}

export interface BuyerPersona {
    id: string;
    title: string;
    focus: string;
    description: string;
    examples: string[];
    scenarioIds: string[];
}

export interface BuyerLibrary {
    bundleId: string;
    modeId: string;
    voiceEnabled: boolean;
    scenarios: BuyerScenario[];
    personas: BuyerPersona[];
    previewOnly?: boolean;
}

export interface CoachingPoint {
    skill: string;
    title: string;
    messageIndex: number;
    quote: string;
    finding: string;
    isStrength: boolean;
    replyIndex?: number | null;
    replyQuote?: string | null;
}

export interface TrainingPlanStep {
    skill: string;
    title: string;
    exercise: string;
    example: string;
    check: string;
    afterDays: number;
    repeated: boolean;
    practiceScenario?: { scenarioId: string; title: string } | null;
}

export interface DialogFeedback {
    scoreConfirmed?: boolean | null;
    scoreNote?: string | null;
    evidence?: CoachingPoint[];
    trainingPlan?: TrainingPlanStep[];
    summary: string;
    content: string;
    score: number;
    generatedAt: string;
    xpEarned: number;
}

export interface DialogSession {
    scenario?: BuyerScenario | null;
    persona?: Pick<BuyerPersona, "id" | "title"> | null;
    difficulty?: BuyerLevel | null;
    id: string;
    bundleId: string;
    modeId: string;
    status: "active" | "completed" | "abandoned";
    messages: DialogMessage[];
    feedback: DialogFeedback | null;
    xpEarned: number;
    createdAt: string;
    completedAt: string | null;
}

export interface DialogSessionSummary {
    practiceFocus?: string | null;
    id: string;
    bundleId: string;
    modeId: string;
    modeTitle: string;
    bundleTitle: string;
    status: "active" | "completed" | "abandoned";
    messageCount: number;
    xpEarned: number;
    createdAt: string;
    completedAt: string | null;
}

export function isPracticeServiceUnavailable(error: Error | null) {
    return error instanceof TypeError || error instanceof RequestTimeoutError
        || (error instanceof ApiError && [502, 503, 504].includes(error.status));
}

function practiceRefetchInterval(query: { state: { error: Error | null } }) {
    return isPracticeServiceUnavailable(query.state.error) ? 5_000 : false;
}

export function useDialogBundles() {
    return useQuery({
        queryKey: ["dialog", "bundles"],
        refetchInterval: practiceRefetchInterval,
        queryFn: () => apiClient.get<DialogBundle[]>("/dialog/bundles"),
    });
}

export function useDialogModes(bundleId: string) {
    return useQuery({
        queryKey: ["dialog", "bundles", bundleId, "modes"],
        refetchInterval: practiceRefetchInterval,
        queryFn: () => apiClient.get<DialogMode[]>(`/dialog/bundles/${bundleId}/modes`),
        enabled: !!bundleId,
    });
}

export function useDialogSessions() {
    return useQuery({
        queryKey: ["dialog", "sessions"],
        queryFn: () => apiClient.get<DialogSessionSummary[]>("/dialog/sessions"),
    });
}

export async function fetchDialogSession(sessionId: string): Promise<DialogSession> {
    const saved = await apiClient.get<DialogSession>(`/dialog/sessions/${encodeURIComponent(sessionId)}`);
    return saved.feedback ? { ...saved, feedback: { ...saved.feedback, xpEarned: saved.xpEarned ?? saved.feedback.xpEarned } } : saved;
}

export function useDialogSession(sessionId: string | null) {
    return useQuery({
        queryKey: ["dialog", "sessions", sessionId],
        queryFn: () => fetchDialogSession(sessionId!),
        enabled: !!sessionId,
    });
}

export interface DialogSessionCompanyContext {
    companyName: string;
    companyDescription: string;
    callGoal?: string;
    personaName?: string;
    personaPosition?: string;
    personaPersonality?: string;
    personaDifficulty?: string;
}

export async function startDialogSession(
    bundleId: string,
    modeId: string,
    companyContext?: DialogSessionCompanyContext,
    customScenario?: string,
    practice?: { scenarioId?: string; personaId?: string; difficulty: BuyerLevel },
): Promise<DialogSession> {
    return apiClient.post<DialogSession>("/dialog/sessions", {
        bundleId,
        modeId,
        ...(companyContext ? { companyContext } : {}),
        ...(customScenario ? { customScenario } : {}),
        ...practice,
    });
}

export async function sendDialogMessage(sessionId: string, content: string): Promise<DialogMessage> {
    return apiClient.post<DialogMessage>(`/dialog/sessions/${sessionId}/messages`, { content });
}

/**
 * Feedback generation goes through the LLM; the backend caps its own upstream call at 90s,
 * so anything past this budget is a request that will never answer. Without a cap the caller
 * sits on "Готовим разбор…" forever.
 */
const COMPLETE_SESSION_TIMEOUT_MS = 120_000;

/**
 * Completes the session and returns AI feedback. Returns null when the call
 * had no user messages (backend responds 204) — nothing was evaluated and
 * no feedback should be shown.
 *
 * A session that is already completed (double hang-up, or a retry after the first
 * attempt timed out client-side while the backend finished it) is answered with the
 * stored feedback instead of an error.
 */
export async function completeDialogSession(sessionId: string): Promise<DialogFeedback | null> {
    try {
        const feedback = await apiClient.post<DialogFeedback | undefined>(
            `/dialog/sessions/${sessionId}/complete`,
            {},
            { timeoutMs: COMPLETE_SESSION_TIMEOUT_MS },
        );
        return feedback ?? null;
    } catch (error) {
        if (!(error instanceof ApiError) || error.status !== 400) throw error;

        const session = await fetchDialogSession(sessionId);
        if (session.status === "active") throw error;
        return session.feedback;
    }
}

export async function deleteDialogSession(sessionId: string): Promise<void> {
    return apiClient.delete(`/dialog/sessions/${sessionId}`);
}
