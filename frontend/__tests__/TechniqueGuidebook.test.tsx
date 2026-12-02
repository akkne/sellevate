import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import GuidebookPage from "@/app/(main)/guidebook/page";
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

vi.mock("@/features/skills/hooks/use-techniques", () => ({
    useTechniques: ({ search, tags }: { search?: string; tags: string[] }) => ({
        data: [article, courseArticle].filter((card) => card.name.includes(search ?? "") && tags.every((tag) => card.tags.includes(tag))),
    }),
    useTechniquesMeta: () => ({ data: { skills: [], totalCount: 2, userCounts: { mastered: 0 } } }),
    useTechnique: () => state.failed ? { isError: true, refetch: state.retry } : {
        data: { card: article, body: "Первый абзац.\n\nВторой абзац.", dialogTurns: [] },
    },
    useMarkTechniqueSeen: () => ({ mutate: state.seen }),
}));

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
        render(<GuidebookPage />);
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

    it("filters by a card tag without opening the reading panel", () => {
        vi.spyOn(navigator, "language", "get").mockReturnValue("en-US");
        render(<GuidebookPage />);
        fireEvent.click(screen.getByRole("button", { name: "Filter by tag цена" }));
        expect(screen.queryByRole("dialog")).toBeNull();
        expect(screen.queryByRole("button", { name: courseArticle.name })).toBeNull();
        fireEvent.click(screen.getByRole("button", { name: "Remove tag цена" }));
        expect(screen.getByRole("button", { name: courseArticle.name })).toBeVisible();
    });

    it("retries a failed article without marking it as read", () => {
        vi.spyOn(navigator, "language", "get").mockReturnValue("en-US");
        state.failed = true;
        render(<GuidebookPage />);
        fireEvent.click(screen.getByRole("button", { name: article.name }));
        fireEvent.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Try again" }));
        expect(state.retry).toHaveBeenCalled();
        expect(state.seen).not.toHaveBeenCalled();
    });
});
