import { afterEach, describe, expect, it, vi } from "vitest";
import { fireEvent, render, renderHook, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { BuyerLibrary } from "@/features/dialog/components/buyer-library";
import { useFinishDialog } from "@/features/dialog/hooks/use-finish-dialog";
import { FeedbackModal } from "@/features/dialog/components/feedback-modal";
import { apiClient } from "@/shared/api/api-client";
import DialogPage from "@/app/(main)/dialog/page";
import ChatPage from "@/app/dialog/[bundleId]/[modeId]/page";

const push = vi.fn();
const replace = vi.fn();
let query = "session=last&plan=1";
vi.mock("next/navigation", () => ({
    useRouter: () => ({ push, replace }),
    useParams: () => ({ bundleId: "practice", modeId: "custom" }),
    useSearchParams: () => new URLSearchParams(query),
}));
vi.mock("@/features/voice/hooks/use-voice", () => ({
    useVoice: () => ({ state: "idle", isVoiceAvailable: false }),
}));

const library = {
    bundleId: "practice", modeId: "custom", voiceEnabled: true,
    scenarios: [
        { id: "data", title: "Перенос данных", industry: "Технологии", brief: "Клиент меняет CRM.", goal: "Проверьте перенос." },
        { id: "bakery", title: "Хлеб к открытию", industry: "Доставка", brief: "Елена ищет надёжного поставщика.", goal: "Уточните время доставки." },
    ],
};

function setup(voice = true, supported = true) {
    const cache = new QueryClient({ defaultOptions: { queries: { retry: false, staleTime: Infinity } } });
    cache.setQueryData(["voice", "config"], { enabled: voice });
    vi.stubGlobal("SpeechRecognition", supported ? class {} : undefined);
    vi.stubGlobal("webkitSpeechRecognition", undefined);
    render(<QueryClientProvider client={cache}><BuyerLibrary /></QueryClientProvider>);
    const open = screen.getByRole("button", { name: "Выбрать сценарий" });
    open.focus();
    fireEvent.click(open);
    return { cache, open };
}

afterEach(() => {
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
    push.mockReset();
    replace.mockReset();
    query = "session=last&plan=1";
});

describe("Библиотека переговоров", () => {
    it.each(["ru-RU", "en-US"])("выбирает уровень и сценарий без отправки текста клиента (%s)", async locale => {
        vi.spyOn(navigator, "language", "get").mockReturnValue(locale);
        vi.spyOn(apiClient, "get").mockResolvedValue(library);
        const post = vi.spyOn(apiClient, "post").mockResolvedValue({ id: "first" });
        const { cache } = setup();
        const invalidate = vi.spyOn(cache, "invalidateQueries");
        expect(screen.getByRole("status")).toHaveTextContent("Загружаем сценарии");
        await screen.findByText("Проверьте перенос.");
        const level = screen.getByLabelText("Сложность");
        expect(within(level).getAllByRole("option")).toHaveLength(5);
        fireEvent.change(level, { target: { value: "professional" } });
        expect(screen.getByText(/обоснуйте каждую уступку/)).toBeInTheDocument();
        fireEvent.change(screen.getByLabelText("Поиск по сценариям"), { target: { value: "НАДЕЖНОГО елена" } });
        expect(screen.getByRole("status")).toHaveTextContent("Найдено 1 из 2");
        expect(screen.getByText("Уточните время доставки.")).toBeInTheDocument();
        fireEvent.click(screen.getByRole("button", { name: "Позвонить" }));
        expect(post).toHaveBeenCalledExactlyOnceWith("/dialog/sessions", {
            bundleId: "practice", modeId: "custom", scenarioId: "bakery", difficulty: "professional",
        });
        await waitFor(() => expect(push).toHaveBeenCalledWith("/dialog/practice/custom/voice?session=first"));
        expect(invalidate).toHaveBeenCalledWith({ queryKey: ["dialog", "sessions"] });
    });

    it.each([[false, true], [true, false]])("предлагает только чат при недоступном синтезе или распознавании (%s, %s)", async (voice, supported) => {
        vi.spyOn(apiClient, "get").mockResolvedValue(library);
        const post = vi.spyOn(apiClient, "post");
        setup(voice, supported);
        expect(await screen.findByRole("button", { name: "Начать чат" })).toBeVisible();
        expect(screen.queryByRole("button", { name: "Позвонить" })).toBeNull();
        expect(post).not.toHaveBeenCalled();
    });

    it("позволяет выбрать отрасль и повторить старт чата, если звонки отключены", async () => {
        vi.spyOn(apiClient, "get").mockResolvedValue({ ...library, voiceEnabled: false });
        vi.spyOn(apiClient, "post").mockRejectedValueOnce(new Error("network error")).mockResolvedValue({ id: "abc" });
        setup();
        fireEvent.change(await screen.findByLabelText("Отрасль"), { target: { value: "Доставка" } });
        expect(screen.getByRole("heading", { name: "Хлеб к открытию" })).toBeVisible();
        expect(screen.queryByRole("button", { name: "Позвонить" })).toBeNull();
        fireEvent.click(screen.getByRole("button", { name: "Начать чат" }));
        expect(await screen.findByRole("alert")).toHaveTextContent("Не удалось начать");
        fireEvent.click(screen.getByRole("button", { name: "Начать чат" }));
        await waitFor(() => expect(push).toHaveBeenCalledExactlyOnceWith("/dialog/practice/custom?session=abc"));
    });

    it("восстанавливается после ошибки и пустого поиска, возвращает фокус при Escape", async () => {
        const user = userEvent.setup();
        vi.spyOn(apiClient, "get").mockRejectedValueOnce(new Error("unavailable")).mockResolvedValue(library);
        const { open } = setup();
        fireEvent.click(await screen.findByRole("button", { name: "Повторить" }));
        fireEvent.change(await screen.findByLabelText("Поиск по сценариям"), { target: { value: "нет такого" } });
        expect(screen.queryByRole("button", { name: "Начать чат" })).toBeNull();
        fireEvent.click(screen.getByRole("button", { name: "Сбросить фильтры" }));
        expect(screen.getByRole("status")).toHaveTextContent("Найдено 2 из 2");
        const close = screen.getByRole("button", { name: "Закрыть" });
        close.focus();
        await user.keyboard("{Escape}");
        expect(screen.queryByRole("dialog")).toBeNull();
        expect(open).toHaveFocus();
    });

    it("открывает последний план, даже если позже был разговор без разбора", () => {
        const cache = new QueryClient({ defaultOptions: { queries: { staleTime: Infinity } } });
        const common = {
            bundleId: "practice", modeId: "custom", bundleTitle: "Продажи", modeTitle: "Переезд",
            createdAt: new Date().toISOString(), status: "completed", messageCount: 6,
        };
        cache.setQueryData(["dialog", "bundles"], []);
        cache.setQueryData(["dialog", "custom-scenario-mode"], { bundleId: "practice", modeId: "custom" });
        cache.setQueryData(["dialog", "sessions"], [
            { ...common, id: "in-progress", status: "active" },
            { ...common, id: "ungraded" },
            { ...common, id: "first", practiceFocus: "Обсудить следующий шаг",
                createdAt: "2026-12-01T10:00:00Z", completedAt: "2026-12-01T10:04:00Z" },
            { ...common, id: "last", practiceFocus: "Исследовать риски",
                createdAt: "2026-12-01T09:00:00Z", completedAt: "2026-12-01T10:05:00Z" },
        ]);
        render(<QueryClientProvider client={cache}><DialogPage /></QueryClientProvider>);
        expect(screen.getByRole("link", { name: /Ваш план тренировок Исследовать риски/ }))
            .toHaveAttribute("href", "/dialog/practice/custom?session=last&plan=1");
        expect(screen.queryByText("Обсудить следующий шаг")).toBeNull();
    });

    it.each(["bakery", "removed"])("открывает предложение из плана без автоматического старта (%s)", async id => {
        query = `scenario=${id}`;
        const cache = new QueryClient({ defaultOptions: { queries: { staleTime: Infinity } } });
        cache.setQueryData(["voice", "config"], { enabled: false });
        cache.setQueryData(["dialog", "buyer-scenarios"], library);
        const post = vi.spyOn(apiClient, "post");
        render(<QueryClientProvider client={cache}><BuyerLibrary /></QueryClientProvider>);
        if (id === "bakery") {
            expect(await screen.findByText("Из вашего плана · Доставка")).toBeVisible();
            expect(screen.getByRole("heading", { name: "Хлеб к открытию" })).toBeVisible();
            expect(screen.getByLabelText("Ситуация")).toHaveValue("bakery");
        } else {
            expect(await screen.findByRole("alert")).toHaveTextContent("Сценарий из плана больше недоступен");
        }
        fireEvent.click(screen.getByRole("button", { name: "Закрыть" }));
        expect(post).not.toHaveBeenCalled();
        expect(replace).toHaveBeenCalledWith("/dialog", { scroll: false });
    });

    it("остаётся доступной без открытых модулей", () => {
        const cache = new QueryClient({ defaultOptions: { queries: { staleTime: Infinity } } });
        cache.setQueryData(["dialog", "bundles"], []);
        cache.setQueryData(["dialog", "sessions"], []);
        cache.setQueryData(["dialog", "custom-scenario-mode"], { bundleId: "practice", modeId: "custom" });
        render(<QueryClientProvider client={cache}><DialogPage /></QueryClientProvider>);
        expect(screen.getByRole("button", { name: "Выбрать сценарий" })).toBeVisible();
        expect(screen.getByRole("link", { name: "Психотипы и сценарии" })).toHaveAttribute("href", "/dialog/library");
        expect(screen.queryByText("Диалоговые модули")).toBeNull();
    });
});

describe("Подтверждённый разбор", () => {
    const feedback = {
        summary: "<p>Краткий разбор</p>", content: "<p>Подробный разбор</p>", score: 0, xpEarned: 0,
        generatedAt: "2026-12-30T12:00:00Z", scoreNote: "Две реплики.", scoreConfirmed: true,
        evidence: [{
            skill: "risk", title: "Последствия", messageIndex: 2, quote: "<img src=x> Что случилось?",
            finding: "Проверьте последствия.", isStrength: false, replyIndex: 3, replyQuote: "Тогда всё остановилось.",
        }],
        trainingPlan: [{
            skill: "risk", title: "Спросить о риске", exercise: "Задайте уточняющий вопрос.",
            example: "Сколько длился простой?", check: "Клиент назвал время.", afterDays: 3, repeated: true,
            practiceScenario: { scenarioId: "bakery", title: "Хлеб к открытию" },
        }],
    };
    it.each([true, false])("обновляет свежую историю даже после закрытия звонка с разбором %s", async hasPlan => {
        const cache = new QueryClient({ defaultOptions: { queries: { staleTime: Infinity, retry: false } } });
        const history = ["dialog", "sessions"];
        const detail = [...history, "short-call"];
        const profile = ["profile"];
        for (const key of [history, detail, profile]) cache.setQueryData(key, {});
        let respond!: () => void;
        vi.spyOn(apiClient, "post").mockImplementation(() => new Promise(resolve => {
            respond = () => resolve(hasPlan ? feedback : undefined);
        }));
        const { result, unmount } = renderHook(useFinishDialog, {
            wrapper: ({ children }) => <QueryClientProvider client={cache}>{children}</QueryClientProvider>,
        });
        const completion = result.current("short-call");
        unmount();
        expect(cache.getQueryState(history)?.isInvalidated).toBe(false);
        respond();
        await completion;
        expect(cache.getQueryState(history)?.isInvalidated).toBe(true);
        expect(cache.getQueryState(detail)?.isInvalidated).toBe(true);
        expect(cache.getQueryState(profile)?.isInvalidated).toBe(hasPlan);
        cache.clear();
    });

    it.each(["ru-RU", "en-US"])("различает цитату, упражнение и пример, не выполняет HTML (%s)", locale => {
        vi.spyOn(navigator, "language", "get").mockReturnValue(locale);
        const { container } = render(<FeedbackModal feedback={feedback} onClose={vi.fn()} />);
        expect(container.querySelector("blockquote")).toHaveTextContent("«<img src=x> Что случилось?»");
        expect(container.querySelector("img")).toBeNull();
        expect(screen.getByText("Ваша реплика №3")).toBeVisible();
        expect(screen.getByText("Ответ клиента №4")).toBeVisible();
        expect(screen.getByText("«Тогда всё остановилось.»")).toBeVisible();
        expect(screen.getByText("Две реплики.")).toBeVisible();
        expect(screen.getByText(/уже встречался/)).toBeVisible();
        expect(screen.getByText("2 января")).toBeVisible();
        expect(screen.getByRole("link", { name: /Отработать с другим клиентом Хлеб к открытию/ }))
            .toHaveAttribute("href", "/dialog?scenario=bakery");
        expect(screen.getByText(/Сколько длился простой/)).toBeVisible();
        expect(screen.getByText("0")).toBeVisible();
    });
    it.each(["practice", "other"])("проверяет модуль и загружает план напрямую при устаревшем списке (%s)", async bundleId => {
        const cache = new QueryClient({ defaultOptions: { queries: { staleTime: Infinity, retry: false } } });
        cache.setQueryData(["dialog", "bundles"], []);
        cache.setQueryData(["dialog", "bundles", "practice", "modes"], []);
        cache.setQueryData(["dialog", "sessions"], []);
        const get = vi.spyOn(apiClient, "get").mockResolvedValue({
            id: "last", bundleId, modeId: "custom", status: "completed", messages: [],
            scenario: library.scenarios[0], difficulty: "advanced", xpEarned: 0, feedback,
        });
        const post = vi.spyOn(apiClient, "post");
        render(<QueryClientProvider client={cache}><ChatPage /></QueryClientProvider>);
        if (bundleId === "practice") {
            expect(await screen.findByText("Ваш план тренировок")).toBeVisible();
            expect(screen.getByText("Перенос данных")).toBeVisible();
            fireEvent.click(screen.getByRole("button", { name: "Готово" }));
            expect(screen.getByRole("button", { name: "Показать обратную связь" })).toBeVisible();
            expect(push).not.toHaveBeenCalled();
        } else {
            expect(await screen.findByText(/другому режиму тренировки/)).toBeVisible();
            expect(screen.queryByText("Ваш план тренировок")).toBeNull();
        }
        expect(get).toHaveBeenCalledWith("/dialog/sessions/last");
        expect(post).not.toHaveBeenCalled();
    });

    it("завершает пустую старую сессию обычного модуля без повторной попытки получить разбор", async () => {
        query = "session=last";
        const cache = new QueryClient({ defaultOptions: { queries: { staleTime: Infinity, retry: false } } });
        cache.setQueryData(["dialog", "bundles"], [{ id: "practice", title: "Звонки" }]);
        cache.setQueryData(["dialog", "bundles", "practice", "modes"], [{ id: "custom", key: "public", title: "Контакт" }]);
        cache.setQueryData(["dialog", "sessions"], []);
        vi.spyOn(apiClient, "get").mockImplementation(async path => path === "/dialog/sessions" ? [] : ({
            id: "last", bundleId: "practice", modeId: "custom", status: "active", messages: [],
        }));
        const post = vi.spyOn(apiClient, "post").mockResolvedValue(undefined);
        render(<QueryClientProvider client={cache}><ChatPage /></QueryClientProvider>);
        fireEvent.click(await screen.findByRole("button", { name: "Завершить" }));
        await waitFor(() => expect(post).toHaveBeenCalledTimes(1));
        await waitFor(() => expect(screen.getByRole("textbox")).toBeEnabled());
        expect(screen.queryByRole("button", { name: "Получить разбор" })).toBeNull();
        expect(screen.queryByRole("button", { name: "Завершить" })).toBeNull();
    });

    it("при неопределённом балле оставляет персональный план и скрывает оценку", () => {
        render(<FeedbackModal feedback={{ ...feedback, scoreConfirmed: false }} onClose={vi.fn()} />);
        expect(screen.getByRole("status")).toHaveTextContent("Не удалось подтвердить оценку");
        expect(screen.queryByText("0")).toBeNull();
        expect(screen.getByText("Ваш план тренировок")).toBeVisible();
    });
});
