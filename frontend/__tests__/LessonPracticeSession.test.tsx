import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { act, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, expect, it, vi } from "vitest";
import SessionPage from "@/app/session/[lessonId]/page";
import { apiClient } from "@/shared/api/api-client";
import { useAuthStore } from "@/shared/stores/auth-store";

vi.mock("next/navigation", () => ({
    useRouter: () => ({ push: vi.fn() }),
    useSearchParams: () => new URLSearchParams(),
}));

afterEach(() => {
    useAuthStore.setState({ authenticatedUser: null });
    sessionStorage.clear();
    vi.restoreAllMocks();
});

it("reviews an earlier error before required practice, restores the draft, and counts practice retries once", async () => {
    vi.spyOn(navigator, "language", "get").mockReturnValue("ru-RU");
    useAuthStore.setState({ authenticatedUser: { id: "qa", email: "", displayName: "", isOnboardingCompleted: true, role: "User" } });
    sessionStorage.setItem("lesson-practice:qa:practice", "Когда вам нужен расчёт?");
    vi.spyOn(apiClient, "get").mockImplementation(async path => path.endsWith("/introduction") ? false : [
        { exerciseId: "first", type: "choose_option", sortOrder: 0, content: { situation: "Кому нужен документ?", options: [{ text: "Коллеге" }, { text: "Продавцу" }] } },
        { exerciseId: "choice", type: "choose_option", sortOrder: 1, content: { situation: "Что спросишь о расчёте?", options: [{ text: "Срок" }, { text: "Цена" }] } },
        { exerciseId: "practice", type: "free_text", sortOrder: 2, content: {
            practice_mode: "voice_or_text", lesson_context: { block_title: "Первый звонок", block_number: 1, lesson_number: 1 },
            instruction: "Что скажешь в конце звонка?", evaluation_criteria: ["Уточняет срок."],
        } },
    ]);
    const scored = { isCorrect: true, score: 90, aiFeedback: "Ты уточнил срок.", correctAnswer: null };
    const submit = vi.spyOn(apiClient, "post")
        .mockResolvedValueOnce(scored)
        .mockResolvedValueOnce({ ...scored, isCorrect: false, score: 0 })
        .mockResolvedValueOnce(scored)
        .mockRejectedValueOnce(new Error("offline"))
        .mockResolvedValueOnce({ ...scored, isCorrect: false, score: 30, aiFeedback: "Добавь, кому отправишь расчёт." })
        .mockResolvedValue(scored);
    const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } });
    async function openLesson() {
        const params = Promise.resolve({ lessonId: "qa-lesson" });
        return await act(async () => render(<QueryClientProvider client={client}><SessionPage params={params} /></QueryClientProvider>));
    }
    const firstVisit = await openLesson();
    fireEvent.click(await screen.findByRole("button", { name: /Коллеге/ }));
    fireEvent.click(screen.getByRole("button", { name: "Проверить" }));
    fireEvent.click(await screen.findByRole("button", { name: "Далее" }));
    fireEvent.click(await screen.findByRole("button", { name: /Цена/ }));
    fireEvent.click(screen.getByRole("button", { name: "Проверить" }));
    fireEvent.click(await screen.findByRole("button", { name: "Далее" }));
    fireEvent.click(await screen.findByRole("button", { name: "Разобрать ошибки" }));
    fireEvent.click(await screen.findByRole("button", { name: /Срок/ }));
    fireEvent.click(screen.getByRole("button", { name: "Проверить" }));
    fireEvent.click(await screen.findByRole("button", { name: "Далее" }));

    let answer = await screen.findByRole("textbox", { name: "Твой ответ" });
    expect(answer).toHaveValue("Когда вам нужен расчёт?");
    const checkpoint = "lesson-practice-position:qa:qa-lesson:practice";
    const saved = sessionStorage.getItem(checkpoint);
    expect(JSON.parse(saved!)).toMatchObject({ correctAnswerCount: 1, startTime: expect.any(Number) });
    firstVisit.unmount();
    const restoredEditor = await openLesson();
    answer = await screen.findByRole("textbox", { name: "Твой ответ" });
    expect(answer).toHaveValue("Когда вам нужен расчёт?");
    expect(sessionStorage.getItem(checkpoint)).toBe(saved);
    expect(screen.queryByRole("button", { name: "Пропустить" })).not.toBeInTheDocument();
    fireEvent.change(answer, { target: { value: "   " } });
    expect(screen.getByRole("button", { name: "Отправить ответ" })).toBeDisabled();
    fireEvent.change(answer, { target: { value: "Подготовлю расчёт завтра к трём." } });
    fireEvent.click(screen.getByRole("button", { name: "Отправить ответ" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Не удалось проверить ответ");
    expect(answer).toHaveValue("Подготовлю расчёт завтра к трём.");
    fireEvent.click(screen.getByRole("button", { name: "Отправить ответ" }));
    expect(await screen.findByText("Добавь, кому отправишь расчёт.")).toBeInTheDocument();
    restoredEditor.unmount();
    const restoredFeedback = await openLesson();
    expect(await screen.findByText("Добавь, кому отправишь расчёт.")).toBeInTheDocument();
    expect(submit).toHaveBeenCalledTimes(5);
    fireEvent.click(screen.getByRole("button", { name: "Попробовать ещё" }));
    fireEvent.change(await screen.findByRole("textbox", { name: "Твой ответ" }), { target: { value: "Отправлю расчёт заведующей завтра к трём." } });
    restoredFeedback.unmount();
    const restoredRetry = await openLesson();
    expect(await screen.findByRole("textbox", { name: "Твой ответ" })).toHaveValue("Отправлю расчёт заведующей завтра к трём.");
    fireEvent.click(screen.getByRole("button", { name: "Отправить ответ" }));
    expect(await screen.findByText("Ты уточнил срок.")).toBeInTheDocument();
    restoredRetry.unmount();
    await openLesson();
    fireEvent.click(await screen.findByRole("button", { name: "Завершить урок" }));
    expect(await screen.findByText("33%")).toBeInTheDocument();
    expect(sessionStorage.getItem("lesson-practice:qa:practice:feedback")).toBeNull();
    expect(sessionStorage.getItem("lesson-practice:qa:practice")).toBeNull();
    expect(sessionStorage.getItem(checkpoint)).toBeNull();
    expect(submit).toHaveBeenCalledTimes(6);
});
