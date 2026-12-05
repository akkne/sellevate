import { Suspense } from "react";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { afterEach, describe, expect, it, vi } from "vitest";
import { ActiveAssignmentCard } from "@/features/assignments/components/active-assignment-card";
import SessionPage from "@/app/session/[lessonId]/page";
import { TechniquePracticeLink } from "@/features/skills/components/technique-practice-link";
import { useGuidebookCopy } from "@/features/skills/constants/guidebook-copy";
import type { TechniqueDetail } from "@/features/skills/hooks/use-techniques";
import { apiClient } from "@/shared/api/api-client";

const navigation = vi.hoisted(() => ({ push: vi.fn(), replace: vi.fn() }));
vi.mock("next/navigation", () => ({
    useRouter: () => navigation,
    useSearchParams: () => new URLSearchParams(window.location.search),
}));

const lessonId = "99999999-1111-2222-3333-444444444444";
const slug = "phone-price-objection";
const title = "Почему клиент говорит «дорого»?";
const body = `Как уточнить причину.\n\n[Урок «${title}»](/session/${lessonId})`;
const detail: TechniqueDetail = {
    card: {
        id: "guide", slug, name: "Разбор возражения", summary: "", tags: [], primarySkillIconicName: "sales-basics",
        primarySkillTitle: "Обучение by Sellevate", difficulty: 1, difficultyName: "Novice", sortOrder: 1, masteryLevel: 0,
        masteryPercent: 0, hasDialog: false, hasCase: false, hasCoach: false, isNew: false,
    },
    body, skillIconicNames: ["sales-basics"], dialogTurns: [], case: null, coach: null,
};
const reading = { exerciseId: "reading", type: "theory_card", sortOrder: 0, content: { title: "Теория", body: "Текст", layout: "text" } };
const question = { exerciseId: "question", type: "choose_option", sortOrder: 1, content: {
    situation: "Клиент назвал цену высокой.", instruction: "Что уточнить?", options: [{ text: "С чем сравниваете?" }],
} };

function PracticeButton({ text }: { text: string }) {
    return <TechniquePracticeLink detail={{ ...detail, body: text }} copy={useGuidebookCopy()} />;
}

function clientFor(exercises = [reading, question]) {
    const client = new QueryClient({ defaultOptions: { queries: { retry: false, staleTime: Infinity } } });
    client.setQueryData(["exercises", lessonId], exercises);
    return client;
}

afterEach(() => {
    cleanup();
    window.history.replaceState(null, "", "/");
    vi.restoreAllMocks();
    vi.clearAllMocks();
});

describe("practice from a guidebook article", () => {
    it.each([["ru", "Отработать технику"], ["en", "Practice this technique"]])("uses the source lesson in %s", (locale, label) => {
        vi.spyOn(navigator, "language", "get").mockReturnValue(locale);
        render(<QueryClientProvider client={clientFor()}><PracticeButton text={body} /></QueryClientProvider>);
        expect(screen.getByRole("link", { name: new RegExp(label) })).toHaveAttribute("href", `/session/${lessonId}?technique=${slug}`);
    });

    it("resolves a title-only source within its skill and requires an unambiguous match", () => {
        const client = clientFor();
        const lesson = { title, lessonId };
        client.setQueryData(["lessons", "sales-basics"], [lesson]);
        const button = <PracticeButton text={`Урок «${title}»`} />;
        const first = render(<QueryClientProvider client={client}>{button}</QueryClientProvider>);
        expect(screen.getByRole("link")).toHaveAttribute("href", `/session/${lessonId}?technique=${slug}`);
        first.unmount();
        client.setQueryData(["lessons", "sales-basics"], [lesson, { title, lessonId: "elsewhere" }]);
        render(<QueryClientProvider client={client}>{button}</QueryClientProvider>);
        expect(screen.queryByRole("link")).toBeNull();
    });

    it("offers no practice for a theory-only lesson or an article with no source", () => {
        const client = clientFor([reading]);
        const view = render(<QueryClientProvider client={client}><PracticeButton text={body} /></QueryClientProvider>);
        expect(screen.queryByRole("link")).toBeNull();
        view.rerender(<QueryClientProvider client={client}><PracticeButton text="Самостоятельная памятка." /></QueryClientProvider>);
        expect(screen.queryByRole("link")).toBeNull();
    });

    it.each([
        ["ru", "Вы точно хотите вернуться на главную?", "При следующем открытии урок начнётся сначала.", "Остаться в уроке", "На главную"],
        ["en", "Are you sure you want to go home?", "The next time you open this lesson, you’ll start from the beginning.", "Stay in lesson", "Go home"],
    ])("keeps the active answer until going home is confirmed in %s", async (locale, title, warning, stay, leave) => {
        vi.spyOn(navigator, "language", "get").mockReturnValue(locale);
        const submit = vi.spyOn(apiClient, "post").mockResolvedValue({});
        window.history.replaceState(null, "", `/session/${lessonId}?technique=${slug}`);
        const user = userEvent.setup();
        await act(async () => {
            render(<QueryClientProvider client={clientFor()}><Suspense><SessionPage params={Promise.resolve({ lessonId })} /></Suspense></QueryClientProvider>);
        });

        await user.click(await screen.findByText(question.content.options[0].text));
        const logo = screen.getByRole("button", { name: /Sellevate/ });
        logo.focus();
        await user.keyboard("{Enter}");
        expect(screen.getByRole("dialog", { name: title })).toBeVisible();
        expect(screen.getByText(warning)).toBeVisible();
        expect(navigation.replace).not.toHaveBeenCalled();

        await user.click(screen.getByRole("button", { name: stay }));
        expect(logo).toHaveFocus();
        expect(screen.getByRole("button", { name: "Проверить" })).toBeEnabled();
        await user.click(logo);
        await user.keyboard("{Escape}");
        expect(screen.queryByRole("dialog")).toBeNull();
        expect(navigation.replace).not.toHaveBeenCalled();

        await user.click(logo);
        await user.click(screen.getByRole("button", { name: leave }));
        expect(navigation.replace).toHaveBeenCalledExactlyOnceWith("/tree");
        expect(submit).not.toHaveBeenCalled();
    });

    it("returns a completed assigned lesson to homework and refreshes personal progress", async () => {
        vi.spyOn(navigator, "language", "get").mockReturnValue("en");
        vi.spyOn(apiClient, "post").mockResolvedValue({});
        window.history.replaceState(null, "", `/session/${lessonId}?exit=%2Fteam%2Fhomework`);
        const client = clientFor([question]);
        client.setQueryData(["assignments", "active"], [{
            id: "assigned", title: "Previously assigned lesson", content: [], attemptCount: 0,
        }]);
        client.setQueryData(["skills", "progress-summary"], { completedLessonCount: 0 });
        client.setQueryData(["lessons", "topic", "opening"], [{ lessonId, status: "available" }]);
        await act(async () => {
            render(<QueryClientProvider client={client}><Suspense><SessionPage params={Promise.resolve({ lessonId })} /></Suspense></QueryClientProvider>);
        });
        fireEvent.click(await screen.findByRole("button", { name: /Пропустить/ }));
        fireEvent.click(await screen.findByRole("button", { name: "Back to my homework" }));
        expect(navigation.replace).toHaveBeenCalledWith("/team/homework");
        expect(client.getQueryData(["assignments", "active"])).toBeUndefined();
        expect(client.getQueryData(["skills", "progress-summary"])).toBeUndefined();
        expect(client.getQueryData(["lessons", "topic", "opening"])).toBeUndefined();

        // The learning path may mount before its fresh list arrives.
        vi.spyOn(apiClient, "get").mockResolvedValue([]);
        render(<QueryClientProvider client={client}><ActiveAssignmentCard /></QueryClientProvider>);
        expect(screen.queryByText("Previously assigned lesson")).toBeNull();
        await vi.waitFor(() => expect(client.getQueryData(["assignments", "active"])).toEqual([]));
    });

    it("starts with the real question, submits only that exercise and returns to the article", async () => {
        vi.spyOn(navigator, "language", "get").mockReturnValue("en");
        const submit = vi.spyOn(apiClient, "post").mockResolvedValue({});
        window.history.replaceState(null, "", `/session/${lessonId}?technique=${slug}`);
        const client = clientFor();
        await act(async () => {
            render(<QueryClientProvider client={client}><Suspense><SessionPage params={Promise.resolve({ lessonId })} /></Suspense></QueryClientProvider>);
        });
        expect(await screen.findByText(question.content.situation)).toBeVisible();
        const back = screen.getByRole("button", { name: "Back to technique" });
        fireEvent.click(back);
        expect(navigation.push).toHaveBeenCalledWith(`/guidebook?technique=${slug}`);
        expect(submit).not.toHaveBeenCalled();
        fireEvent.click(screen.getByRole("button", { name: /Пропустить/ }));
        expect(await screen.findByRole("heading", { name: "Practice complete" })).toBeVisible();
        expect(submit).toHaveBeenCalledExactlyOnceWith("/exercises/question/submit", { answer: {}, skipped: true });
        expect(client.getQueryData(["exercises", lessonId])).toEqual([reading, question]);
        fireEvent.click(screen.getByRole("button", { name: "Back to technique" }));
        expect(navigation.push).toHaveBeenCalledTimes(2);
    });
});
