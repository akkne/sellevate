import { fireEvent, render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { CategorizeExercise } from "@/features/exercise/components/categorize-exercise";
import { ChooseOptionExercise } from "@/features/exercise/components/choose-option-exercise";

const choices = {
    situation: "Клиент просит схему.\n\nФото отправишь в чат. Что ещё нужно узнать? Выбери вариант, в котором верны обе части.",
    options: [{ text: "Срок", is_correct: true }, { text: "Цвет", is_correct: false }],
};
const categories = {
    instruction: "Что известно?\n\nКлиент назвал среду.\n\nВыбери категорию для каждой строки.",
    categories: ["Факт", "Догадка"],
    items: [{ text: "День назван", category: "Факт" }, { text: "Время выбрано", category: "Догадка" }],
};

describe("phone course exercises", () => {
    it("promotes the question, preserves the context and checks a keyboard-selected answer once", async () => {
        const onSubmit = vi.fn();
        const user = userEvent.setup();
        render(<ChooseOptionExercise studio content={choices} isSubmitting={false} onSubmit={onSubmit} />);
        expect(screen.getByRole("heading", { name: "Что ещё нужно узнать?" })).toBeInTheDocument();
        expect(screen.getByText("Клиент просит схему.")).toBeInTheDocument();
        expect(screen.getByText("Фото отправишь в чат.")).toBeInTheDocument();
        expect(screen.getByText("Выбери вариант, в котором верны обе части.")).toBeInTheDocument();
        expect(screen.queryByText("Выбери ответ")).toBeNull();
        const first = screen.getByRole("button", { name: "Срок" });
        first.focus();
        await user.keyboard("{Enter}");
        expect(first).toHaveAttribute("aria-pressed", "true");
        expect(onSubmit).not.toHaveBeenCalled();
        first.blur();
        await user.keyboard("2{Enter}");
        expect(onSubmit).toHaveBeenCalledExactlyOnceWith({ selectedOptionIndex: 1 });
    });

    it.each([
        ["Что известно?\n\nКлиент назвал среду.\n\nВыбери категорию для каждой строки.", "Что известно?"],
        ["Клиент назвал среду.\n\nРаспредели факты и догадки", "Распредели факты и догадки"],
    ])("supports the authored category prompt and a keyboard answer for every row (%#)", async (instruction, title) => {
        const user = userEvent.setup();
        const onSubmit = vi.fn();
        render(<CategorizeExercise studio english content={{ ...categories, instruction }} onSubmit={onSubmit} onSkip={vi.fn()} isSubmitting={false} />);
        expect(screen.getByRole("heading", { name: title })).toBeInTheDocument();
        expect(screen.getByText("Клиент назвал среду.")).toBeInTheDocument();
        expect(screen.getByRole("button", { name: "Skip" })).toBeInTheDocument();
        const check = screen.getByRole("button", { name: "Check answer" });
        expect(check).toBeDisabled();
        const first = within(screen.getByRole("group", { name: "День назван" })).getByRole("radio", { name: "Факт" });
        first.focus();
        await user.keyboard(" ");
        expect(first).toBeChecked();
        expect(check).toBeDisabled();
        await user.tab();
        await user.keyboard("{ArrowRight}");
        const second = within(screen.getByRole("group", { name: "Время выбрано" })).getByRole("radio", { name: "Догадка" });
        expect(second).toBeChecked();
        fireEvent.click(check);
        expect(onSubmit).toHaveBeenCalledExactlyOnceWith({ mapping: { 0: "Факт", 1: "Догадка" } });
    });

    it("keeps the course choices visible with English result and retry labels", () => {
        const props = { studio: true, english: true, content: choices, isSubmitting: false, onSubmit: vi.fn() };
        const { rerender } = render(<ChooseOptionExercise {...props} submitError={new Error("offline")} />);
        expect(screen.getByRole("alert")).toHaveTextContent("Couldn’t check your answer. Try again.");
        const chosen = screen.getByRole("button", { name: "Цвет" });
        fireEvent.click(chosen);
        rerender(<ChooseOptionExercise {...props} submittedResult={{
            isCorrect: false, score: 0, explanation: "Клиент уже назвал цвет.", aiFeedback: null, xpEarned: 0,
            newlyUnlockedAchievementKeys: [], correctAnswer: { correctOptionIndex: 0, correctLineIndex: null, order: null },
        }} />);
        expect(chosen).toBeDisabled();
        expect(screen.getByText("Your answer")).toBeInTheDocument();
        expect(screen.getByText("Correct answer")).toBeInTheDocument();
        expect(screen.getByText("Клиент уже назвал цвет.")).toBeInTheDocument();
        expect(screen.getByRole("button", { name: "Continue" })).toBeInTheDocument();
    });
});
