import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { ReviewNoteComposer } from "@/features/org-dialogs/components/review-note-composer";
import { FeedbackTextPreview } from "@/shared/components/feedback-html";

const mutate = vi.hoisted(() => vi.fn());
vi.mock("@/features/org-dialogs/hooks/use-dialog-review-notes", () => ({
    useCreateCoachingNote: () => ({ mutate }),
}));

describe("отправка разбора", () => {
    it("сохраняет комментарий при смене цитаты и отправляет оба варианта", () => {
        const props = {
            sessionId: "session",
            messages: [{ index: 4, role: "user", content: "Когда удобно?", timestamp: "" }],
            onClearSelection: vi.fn(),
        };
        const { rerender } = render(<ReviewNoteComposer {...props} selection={null} />);
        const button = screen.getByRole("button", { name: "Отправить менеджеру" });
        expect(button).toBeDisabled();
        fireEvent.change(screen.getByRole("textbox", { name: "Комментарий" }), { target: { value: "Хороший вопрос" } });
        rerender(<ReviewNoteComposer {...props} selection={{ fromIndex: 4, toIndex: 4 }} />);
        fireEvent.click(button);
        expect(mutate).toHaveBeenLastCalledWith({
            sessionId: "session", quotedText: "Когда удобно?", quotedFromMessageIndex: 4, quotedToMessageIndex: 4, comment: "Хороший вопрос",
        }, expect.anything());
        fireEvent.click(screen.getByRole("button", { name: "Убрать цитату" }));
        expect(props.onClearSelection).toHaveBeenCalledOnce();
        rerender(<ReviewNoteComposer {...props} selection={null} />);
        fireEvent.click(button);
        expect(mutate).toHaveBeenLastCalledWith({
            sessionId: "session", quotedText: null, quotedFromMessageIndex: null, quotedToMessageIndex: null, comment: "Хороший вопрос",
        }, expect.anything());
    });

    it("показывает текст старой практики без маркеров", () => {
        const { container } = render(<FeedbackTextPreview html="<p>[SUMMARY] Вопрос {SUMMARY} задан вовремя.</p>" />);
        expect(container.textContent).toBe("Вопрос задан вовремя.");
    });
});
