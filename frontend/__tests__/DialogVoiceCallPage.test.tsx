import { describe, it, expect, vi, beforeEach } from "vitest";
import { act, render, screen, fireEvent, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";

const mockPush = vi.fn();
let mockSessionParam: string | null = null;
vi.mock("next/navigation", () => ({
    useRouter: () => ({ push: mockPush }),
    useParams: () => ({ bundleId: "bundle-1", modeId: "mode-1" }),
    useSearchParams: () => ({ get: (key: string) => (key === "session" ? mockSessionParam : null) }),
}));

let mockBundles: { id: string; title: string }[] | undefined;
const completeDialogSession = vi.fn(async () => null);
const storedSession = { id: "sess-7", bundleId: "bundle-1", modeId: "mode-1", status: "active" };
const fetchDialogSession = vi.fn(async () => storedSession);
vi.mock("@/features/dialog/hooks/use-dialog", () => ({
    useDialogBundles: () => ({ data: mockBundles }),
    useDialogModes: () => ({
        data: [{ id: "mode-1", title: "Свой сценарий", description: "", voiceEnabled: true }],
    }),
    completeDialogSession: (...args: unknown[]) => completeDialogSession(...args),
    fetchDialogSession: (...args: unknown[]) => fetchDialogSession(...args),
}));

let usage: { accountLimitSeconds: number; accountRemainingSeconds: number } | undefined;
vi.mock("@/features/voice/hooks/use-voice-usage", () => ({
    useVoiceUsage: () => ({ data: usage, refetch: vi.fn() }),
}));

let capturedVoiceOptions: Record<string, unknown> | null = null;
// Mirrors the real hook: the session is reported ready whether it was just created or handed in.
const startVoiceMock = vi.fn(async () => {
    const sessionId = (capturedVoiceOptions?.sessionId as string | null) ?? "sess-new";
    (capturedVoiceOptions?.onSessionReady as ((id: string) => void) | undefined)?.(sessionId);
});
const stopVoiceMock = vi.fn();
const endSessionMock = vi.fn();
let canInterrupt = false;
const interruptPlayback = vi.fn(() => {
    canInterrupt = false;
    return true;
});
vi.mock("@/features/voice/hooks/use-voice", () => ({
    useVoice: (options: Record<string, unknown>) => {
        capturedVoiceOptions = options;
        return {
            state: canInterrupt ? "playing" : "idle",
            canInterrupt,
            interruptPlayback,
            currentTranscript: "",
            turnMode: "manual",
            changeTurnMode: vi.fn(),
            sendTurn: vi.fn(),
            pauseSeconds: 3,
            isVoiceAvailable: true,
            preparePlayback: vi.fn(async () => true),
            startVoice: startVoiceMock,
            stopVoice: stopVoiceMock,
            endSession: endSessionMock,
        };
    },
}));

import VoiceCallPage from "@/app/dialog/[bundleId]/[modeId]/voice/page";

function renderPage() {
    const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
        <QueryClientProvider client={queryClient}>
            <VoiceCallPage />
        </QueryClientProvider>
    );
}

describe("VoiceCallPage — pre-started sessions", () => {
    beforeEach(() => {
        usage = undefined;
        mockPush.mockReset();
        completeDialogSession.mockReset();
        completeDialogSession.mockResolvedValue(null);
        fetchDialogSession.mockReset();
        fetchDialogSession.mockResolvedValue(storedSession);
        startVoiceMock.mockClear();
        stopVoiceMock.mockClear();
        endSessionMock.mockClear();
        interruptPlayback.mockClear();
        canInterrupt = false;
        capturedVoiceOptions = null;
        mockSessionParam = null;
        mockBundles = [{ id: "bundle-1", title: "Холодные звонки" }];
    });

    it("shows unlimited voice access without a countdown in an English browser", () => {
        const language = vi.spyOn(window.navigator, "language", "get").mockReturnValue("en-US");
        try {
            usage = { accountLimitSeconds: 0, accountRemainingSeconds: -1 };
            renderPage();
            expect(screen.getByText("Без лимита")).toBeVisible();
            expect(screen.getByRole("button", { name: "Позвонить" })).toBeEnabled();
            expect(screen.queryByText(/Осталось/)).toBeNull();
        } finally {
            language.mockRestore();
        }
    });

    it("keeps exhausted accounts from calling", () => {
        usage = { accountLimitSeconds: 300, accountRemainingSeconds: 0 };
        renderPage();
        expect(screen.getByRole("button", { name: "Позвонить" })).toBeDisabled();
    });

    it.each(["ru-RU", "en-US"])("interrupts playback in manual mode without ending the call (%s)", async (locale) => {
        const language = vi.spyOn(window.navigator, "language", "get").mockReturnValue(locale);
        try {
            const user = userEvent.setup();
            mockSessionParam = "sess-7";
            renderPage();
            expect(screen.getByText("Нажмите «Позвонить», чтобы связаться с собеседником")).toBeInTheDocument();
            expect(screen.queryByRole("button", { name: "Перебить" })).toBeNull();
            fireEvent.click(screen.getByRole("button", { name: "Позвонить" }));
            await screen.findByRole("button", { name: "Завершить звонок" });
            const transcript = capturedVoiceOptions?.onTranscript as (text: string) => void;
            const respond = capturedVoiceOptions?.onAiText as (text: string) => void;
            const finish = capturedVoiceOptions?.onAiResponse as (text: string, stop: boolean, id: string) => void;
            act(() => {
                transcript("У вас есть вопросы?");
                respond("Сравню предложения.");
            });
            expect(screen.queryByRole("button", { name: "Перебить" })).toBeNull();
            act(() => {
                canInterrupt = true;
                respond("Вернусь завтра.");
                finish("Сравню предложения. Вернусь завтра.", false, String(capturedVoiceOptions?.sessionId));
            });
            const interrupt = screen.getByRole("button", { name: "Перебить" });
            expect(screen.getByText("Нажмите «Перебить», чтобы включить микрофон")).toBeInTheDocument();
            expect(screen.getByRole("button", { name: "По кнопке" })).toHaveAttribute("aria-pressed", "true");
            interruptPlayback.mockReturnValueOnce(false);
            fireEvent.click(interrupt);
            expect(screen.queryByText(/озвучка прервана/)).toBeNull();
            interrupt.focus();
            await user.keyboard("{Enter}");
            expect(interruptPlayback).toHaveBeenCalled();
            expect(screen.queryByRole("button", { name: "Перебить" })).toBeNull();
            expect(screen.getByRole("button", { name: "Отправить реплику" })).toBeDisabled();
            const bubble = screen.getByText("Сравню предложения. Вернусь завтра.").closest(".tr-bubble");
            expect(bubble).toHaveTextContent("озвучка прервана");
            expect(screen.getByText("У вас есть вопросы?").closest(".tr-bubble")).not.toHaveClass("interrupted");
            act(() => {
                transcript("Можно уточнить?");
                respond("Да.");
            });
            expect(screen.getByText("Да.").closest(".tr-bubble")).not.toHaveClass("interrupted");
            expect(screen.getAllByText(/озвучка прервана/)).toHaveLength(1);
            expect(completeDialogSession).not.toHaveBeenCalled();
            expect(stopVoiceMock).not.toHaveBeenCalled();
            expect(endSessionMock).not.toHaveBeenCalled();
        } finally {
            language.mockRestore();
        }
    });

    it("hands a ?session= id straight to the voice pipeline", () => {
        // A custom scenario is created before this page loads; reusing the session is what keeps the
        // scenario attached. Creating a fresh one here would produce a context-free conversation.
        mockSessionParam = "sess-7";
        renderPage();

        expect(capturedVoiceOptions?.sessionId).toBe("sess-7");
    });

    it("starts with no session when the URL carries none", () => {
        renderPage();

        expect(capturedVoiceOptions?.sessionId).toBeNull();
    });

    it.each(["id", "bundleId", "modeId"])("refuses a session with a mismatched %s", async field => {
        mockSessionParam = "sess-7";
        fetchDialogSession.mockResolvedValue({ ...storedSession, [field]: "other" });
        renderPage();
        fireEvent.click(screen.getByRole("button", { name: "Позвонить" }));
        expect(await screen.findByRole("alert")).toHaveTextContent("Не удалось открыть разговор");
        expect(startVoiceMock).not.toHaveBeenCalled();
    });

    it("starts a single conversation when the call button is tapped twice", async () => {
        mockSessionParam = "sess-7";
        renderPage();
        const button = screen.getByRole("button", { name: "Позвонить" });
        fireEvent.click(button);
        fireEvent.click(button);
        await screen.findByText("00:00");
        expect(startVoiceMock).toHaveBeenCalledTimes(1);
    });

    it("connects the call when the pre-started session is reused", async () => {
        // Regression: reusing a session skipped the "session ready" callback, so the call stayed
        // on «Соединение…» for its whole duration and never started the timer.
        mockSessionParam = "sess-7";
        renderPage();

        fireEvent.click(screen.getByRole("button", { name: "Позвонить" }));

        // The header switches from «ЗВОНИМ» to the running call timer only once the call connects.
        expect(await screen.findByText("00:00")).toBeTruthy();
        expect(screen.queryByText("ЗВОНИМ")).toBeNull();
    });

    it("completes the pre-started session on hang-up instead of hanging on «Готовим разбор…»", async () => {
        mockSessionParam = "sess-7";
        renderPage();

        fireEvent.click(screen.getByRole("button", { name: "Позвонить" }));
        fireEvent.click(await screen.findByRole("button", { name: "Завершить звонок" }));

        await waitFor(() => expect(completeDialogSession).toHaveBeenCalledWith("sess-7"));
        await waitFor(() => expect(screen.queryByText("Готовим разбор…")).toBeNull());
    });

    it("ends a newly created practice call when the persona refuses to continue", async () => {
        renderPage();
        // Recognition keeps the callback installed at pickup, before the session exists.
        const respond = capturedVoiceOptions?.onAiResponse as (text: string, stop: boolean, id: string) => void;
        fireEvent.click(screen.getByRole("button", { name: "Позвонить" }));
        await screen.findByText("00:00");

        act(() => respond("Давайте общаться вежливо.", false, "sess-new"));
        expect(completeDialogSession).not.toHaveBeenCalled();
        act(() => respond("Так со мной разговаривать не нужно. Всего доброго.", true, "sess-new"));

        await waitFor(() => expect(completeDialogSession).toHaveBeenCalledWith("sess-new"));
        expect(completeDialogSession).toHaveBeenCalledTimes(1);
        expect(screen.queryByRole("button", { name: "Завершить звонок" })).toBeNull();
    });

    it("refuses to call a scenario session that was already played out", async () => {
        // Regression: calling on a finished session produced a persona that never said a word —
        // the backend refuses the turn and the stream comes back empty.
        mockSessionParam = "sess-7";
        fetchDialogSession.mockResolvedValue({ ...storedSession, status: "completed" });
        renderPage();

        fireEvent.click(screen.getByRole("button", { name: "Позвонить" }));

        expect(await screen.findByRole("alert")).toBeTruthy();
        expect(startVoiceMock).not.toHaveBeenCalled();
        fireEvent.click(await screen.findByRole("button", { name: "К сценариям" }));
        expect(mockPush).toHaveBeenCalledWith("/dialog/bundle-1");
    });

    it("sends the user back for a new scenario instead of redialling a spent one", async () => {
        mockSessionParam = "sess-7";
        renderPage();

        fireEvent.click(screen.getByRole("button", { name: "Позвонить" }));
        fireEvent.click(await screen.findByRole("button", { name: "Завершить звонок" }));

        await waitFor(() => expect(completeDialogSession).toHaveBeenCalledWith("sess-7"));
        expect(await screen.findByRole("button", { name: "К сценариям" })).toBeTruthy();
        expect(screen.queryByRole("button", { name: "Позвонить" })).toBeNull();
    });

    it("goes back to the bundle when the bundle is a visible one", () => {
        renderPage();

        fireEvent.click(screen.getByLabelText("Назад к сценариям"));

        expect(mockPush).toHaveBeenCalledWith("/dialog/bundle-1");
    });

    it("goes back to the practice page when the bundle is hidden", () => {
        // Hidden bundles (custom scenario, company call) are absent from GET /dialog/bundles, so
        // there is no mode list to return to.
        mockBundles = [{ id: "some-other-bundle", title: "Другое" }];
        renderPage();

        fireEvent.click(screen.getByLabelText("Назад к сценариям"));

        expect(mockPush).toHaveBeenCalledWith("/dialog");
    });

    it("keeps the old destination while the bundle list is still loading", () => {
        mockBundles = undefined;
        renderPage();

        fireEvent.click(screen.getByLabelText("Назад к сценариям"));

        expect(mockPush).toHaveBeenCalledWith("/dialog/bundle-1");
    });
});
