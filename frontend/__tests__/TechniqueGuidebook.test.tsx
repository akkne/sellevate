import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import GuidebookPage from "@/app/(main)/guidebook/page";
import { apiClient } from "@/shared/api/api-client";
import type { TechniqueCard } from "@/features/skills/hooks/use-techniques";

const state = vi.hoisted(() => ({ seen: vi.fn(), retry: vi.fn(), failed: false }));

const article: TechniqueCard = {
    id: "guide", slug: "received-example", name: "Проверка расчёта", summary: "Когда согласуешь объём.",
    tags: ["цена"], teamSource: "Тренинг отдела", primarySkillTitle: null, primarySkillIconicName: null,
    isNew: true, sortOrder: 1, masteryLevel: 0, masteryPercent: 0, difficulty: 1, difficultyName: "Novice",
    hasCase: false, hasCoach: false, hasDialog: false,
};

const courseArticle: TechniqueCard = {
    ...article, id: "course", slug: "course-example", name: "Пауза после вопроса", teamSource: null, tags: ["диалог"],
};

vi.mock("@/features/skills/hooks/use-techniques", async (importOriginal) => ({
    ...await importOriginal<typeof import("@/features/skills/hooks/use-techniques")>(),
    useTechniques: ({ search, tags }: { search?: string; tags: string[] }) => ({
        data: [article, courseArticle].filter((card) => card.name.includes(search ?? "") && tags.every((tag) => card.tags.includes(tag))),
    }),
    useTechnique: (slug: string) => state.failed ? { isError: true, refetch: state.retry } : {
        data: { card: slug === article.slug ? article : courseArticle, body: "Первый абзац.\n\nВторой абзац.", dialogTurns: [] },
    },
    useMarkTechniqueSeen: () => ({ mutate: state.seen }),
}));

function renderGuidebook() {
    return render(<QueryClientProvider client={new QueryClient()}><GuidebookPage /></QueryClientProvider>);
}

beforeEach(() => {
    HTMLDialogElement.prototype.show = function () { this.setAttribute("open", ""); };
    HTMLDialogElement.prototype.showModal = function () { this.setAttribute("open", ""); };
    HTMLDialogElement.prototype.close = function () { this.removeAttribute("open"); };
    state.failed = false;
});

afterEach(() => { cleanup(); vi.clearAllMocks(); vi.restoreAllMocks(); });

describe("technique guidebook", () => {
    it.each([
        ["ru-RU", "От команды", "Закрыть панель", "Поиск техник", "Ничего не найдено"],
        ["en-US", "From your team", "Close panel", "Search techniques", "No matches found"],
    ])("reads a team article and searches in %s", (language, teamFilter, close, search, empty) => {
        vi.spyOn(navigator, "language", "get").mockReturnValue(language);
        renderGuidebook();
        expect(screen.queryByRole("button", { name: /^(Все|All|Первый разговор)$/ })).toBeNull();
        expect(screen.queryByText(/^(НОВОЕ|NEW)$/)).toBeNull();
        expect(screen.getByRole("button", { name: courseArticle.name })).toBeVisible();
        fireEvent.click(screen.getByRole("button", { name: teamFilter }));
        expect(screen.queryByRole("button", { name: courseArticle.name })).toBeNull();
        const trigger = screen.getByRole("button", { name: article.name });
        trigger.focus();
        fireEvent.click(trigger);
        const reader = within(screen.getByRole("dialog", { name: article.name }));
        expect(reader.getByText("Тренинг отдела")).toBeVisible();
        expect(reader.getByText("Второй абзац.").tagName).toBe("P");
        expect(state.seen).toHaveBeenCalledTimes(1);
        const closeButton = reader.getByRole("button", { name: close });
        closeButton.focus();
        fireEvent.click(closeButton);
        expect(trigger).toHaveFocus();
        expect(screen.queryByRole("dialog")).toBeNull();
        fireEvent.change(screen.getByRole("searchbox", { name: search }), { target: { value: "unknown" } });
        expect(screen.getByRole("heading", { name: empty })).toBeVisible();
    });

    it.each([
        ["ru-RU", "ru", "Подобрать с ИИ", "Открыть технику"],
        ["en-US", "en", "Ask AI", "Open technique"],
    ])("opens a semantic match outside literal results in %s", async (locale, language, submit, open) => {
        vi.spyOn(navigator, "language", "get").mockReturnValue(locale);
        const reason = "Дай собеседнику время подумать.";
        const post = vi.spyOn(apiClient, "post").mockResolvedValue({ technique: courseArticle, reason });
        renderGuidebook();
        const goal = "Хочу перестать перебивать клиента";
        fireEvent.change(screen.getByRole("searchbox"), { target: { value: goal } });
        expect(post).not.toHaveBeenCalled();
        fireEvent.click(screen.getByRole("button", { name: submit }));
        expect(await screen.findByText(reason)).toBeVisible();
        expect(screen.getByText(language === "ru" ? "1 техника · освоено 0" : "1 technique · mastered 0")).toBeVisible();
        expect(post).toHaveBeenCalledWith("/techniques/recommend", { goal, language, tags: [], teamOnly: false });
        const trigger = screen.getByRole("button", { name: open });
        fireEvent.click(trigger);
        const reader = screen.getByRole("dialog", { name: courseArticle.name });
        fireEvent.keyDown(reader, { key: "Escape" });
        expect(trigger).toHaveFocus();
        fireEvent.change(screen.getByRole("searchbox"), { target: { value: "" } });
        expect(screen.queryByText(reason)).toBeNull();
    });

    it("counts a recommendation already shown in keyword results once", async () => {
        vi.spyOn(navigator, "language", "get").mockReturnValue("en-US");
        vi.spyOn(apiClient, "post").mockResolvedValue({ technique: article, reason: "Practice this question." });
        renderGuidebook();
        fireEvent.change(screen.getByRole("searchbox"), { target: { value: article.name } });
        fireEvent.click(screen.getByRole("button", { name: "Ask AI" }));
        await screen.findByRole("region", { name: "AI recommendation" });
        expect(screen.getByText("1 technique · mastered 0")).toBeVisible();
    });

    it("keeps keyword browsing usable when AI fails or has no match", async () => {
        vi.spyOn(navigator, "language", "get").mockReturnValue("en-US");
        vi.spyOn(apiClient, "post").mockRejectedValueOnce(new Error("offline"))
            .mockResolvedValueOnce({ technique: null, reason: null });
        renderGuidebook();
        fireEvent.change(screen.getByRole("searchbox"), { target: { value: article.name } });
        const submit = screen.getByRole("button", { name: "Ask AI" });
        fireEvent.click(submit);
        expect(await screen.findByText("Couldn’t suggest a technique. Try again.")).toBeVisible();
        expect(screen.getByRole("button", { name: article.name })).toBeVisible();
        fireEvent.click(submit);
        expect(await screen.findByText(/no matching technique/)).toBeVisible();
    });

    it("filters by a card tag without opening the reading panel", () => {
        vi.spyOn(navigator, "language", "get").mockReturnValue("en-US");
        renderGuidebook();
        fireEvent.click(screen.getByRole("button", { name: "Filter by tag цена" }));
        expect(screen.queryByRole("dialog")).toBeNull();
        expect(screen.queryByRole("button", { name: courseArticle.name })).toBeNull();
        fireEvent.click(screen.getByRole("button", { name: "Remove tag цена" }));
        expect(screen.getByRole("button", { name: courseArticle.name })).toBeVisible();
    });

    it("retries a failed article without marking it as read", () => {
        vi.spyOn(navigator, "language", "get").mockReturnValue("en-US");
        state.failed = true;
        renderGuidebook();
        fireEvent.click(screen.getByRole("button", { name: article.name }));
        fireEvent.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Try again" }));
        expect(state.retry).toHaveBeenCalled();
        expect(state.seen).not.toHaveBeenCalled();
    });
});
