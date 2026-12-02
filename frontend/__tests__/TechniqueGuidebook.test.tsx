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

vi.mock("@/features/skills/hooks/use-techniques", () => ({
    useTechniques: ({ search }: { search?: string }) => ({ data: search && !article.name.includes(search) ? [] : [article] }),
    useTechniquesMeta: () => ({ data: { skills: [], totalCount: 1, userCounts: { mastered: 0 } } }),
    useTechnique: () => state.failed ? { isError: true, refetch: state.retry } : {
        data: { card: article, body: "Первый абзац.\n\nВторой абзац.", dialogTurns: [] },
    },
    useMarkTechniqueSeen: () => ({ mutate: state.seen }),
}));

beforeEach(() => {
    HTMLDialogElement.prototype.showModal = function () { this.setAttribute("open", ""); };
    HTMLDialogElement.prototype.close = function () { this.removeAttribute("open"); };
    state.failed = false;
});

afterEach(() => { cleanup(); vi.clearAllMocks(); vi.restoreAllMocks(); });

describe("technique guidebook", () => {
    it.each([
        ["ru-RU", "От команды", "Закрыть технику", "Найти технику или ситуацию", "Техники не найдены"],
        ["en-US", "From your team", "Close technique", "Find a technique or situation", "No matching techniques"],
    ])("reads a team article and searches in %s", (language, section, close, search, empty) => {
        vi.spyOn(navigator, "language", "get").mockReturnValue(language);
        render(<GuidebookPage />);
        expect(screen.getByRole("heading", { name: section })).toBeVisible();
        fireEvent.click(screen.getByRole("button", { name: article.name }));
        const reader = within(screen.getByRole("dialog", { name: article.name }));
        expect(reader.getByText("Тренинг отдела")).toBeVisible();
        expect(reader.getByText("Второй абзац.").tagName).toBe("P");
        expect(state.seen).toHaveBeenCalledTimes(1);
        fireEvent.click(reader.getByRole("button", { name: close }));
        expect(screen.queryByRole("dialog")).toBeNull();
        fireEvent.change(screen.getByRole("searchbox", { name: search }), { target: { value: "unknown" } });
        expect(screen.getByRole("heading", { name: empty })).toBeVisible();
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
