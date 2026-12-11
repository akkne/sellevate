import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { act, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, expect, it, vi } from "vitest";
import SessionPage from "@/app/session/[lessonId]/page";
import { apiClient } from "@/shared/api/api-client";

vi.mock("next/navigation", () => ({
    useRouter: () => ({ push: vi.fn() }),
    useSearchParams: () => new URLSearchParams(),
}));

afterEach(() => vi.restoreAllMocks());

it.each([
    ["ru-RU", "Дальше", "Не удалось сохранить прогресс. Попробуй ещё раз."],
    ["en-US", "Дальше", "Не удалось сохранить прогресс. Попробуй ещё раз."],
])("advances saved theory cards and scores only practice (%s)", async (locale, next, saveError) => {
    vi.spyOn(navigator, "language", "get").mockReturnValue(locale);
    const practice = {
        type: "choose_option",
        content: { situation: "Как ответишь?", options: [{ text: "Уточню срок" }, { text: "Предложу скидку" }] },
    };
    vi.spyOn(apiClient, "get").mockResolvedValue([
        { exerciseId: "intro", type: "theory_card", sortOrder: 0, content: { layout: "text", body: "Сначала уточни задачу." } },
        { exerciseId: "example", type: "theory_card", sortOrder: 1, content: { layout: "quote", text: "Когда понадобится расчёт?" } },
        { ...practice, exerciseId: "question", sortOrder: 2 },
        { ...practice, exerciseId: "followup", sortOrder: 3 },
    ]);
    const success = {
        isCorrect: true,
        score: 100,
        xpEarned: 0,
        explanation: null,
        aiFeedback: null,
        correctAnswer: null,
        newlyUnlockedAchievementKeys: [],
    };
    const submit = vi.spyOn(apiClient, "post")
        .mockRejectedValueOnce(new Error("offline"))
        .mockResolvedValue(success);
    const client = new QueryClient({
        defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
    });
    const params = Promise.resolve({ lessonId: "phone-sales" });
    await act(async () => {
        render(
            <QueryClientProvider client={client}>
                <SessionPage params={params} />
            </QueryClientProvider>
        );
    });

    expect(await screen.findByText("Сначала уточни задачу.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: next }));
    expect(await screen.findByRole("alert")).toHaveTextContent(saveError);
    expect(screen.getByText("Сначала уточни задачу.")).toBeInTheDocument();
    expect(screen.queryByText("Когда понадобится расчёт?", { exact: false })).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: next }));
    expect(await screen.findByText("Когда понадобится расчёт?", { exact: false })).toBeInTheDocument();
    expect(screen.queryByRole("alert")).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: next }));

    fireEvent.click(await screen.findByRole("button", { name: /Уточню срок/ }));
    fireEvent.click(screen.getByRole("button", { name: "Проверить" }));
    fireEvent.click(await screen.findByRole("button", { name: "Далее" }));
    submit.mockResolvedValueOnce({ ...success, isCorrect: false, score: 0 });
    fireEvent.click(screen.getByRole("button", { name: "Пропустить" }));
    expect(await screen.findByText("50%")).toBeInTheDocument();
    expect(submit.mock.calls).toEqual([
        ["/exercises/intro/submit", { answer: {} }],
        ["/exercises/intro/submit", { answer: {} }],
        ["/exercises/example/submit", { answer: {} }],
        ["/exercises/question/submit", { answer: { selectedOptionIndex: 0 } }],
        ["/exercises/followup/submit", { answer: {}, skipped: true }],
    ]);
});
