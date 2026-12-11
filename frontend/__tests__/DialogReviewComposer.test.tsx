import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { ReviewNoteComposer } from "@/features/org-dialogs/components/review-note-composer";
import { FeedbackTextPreview } from "@/shared/components/feedback-html";

import { useCreateCoachingNote } from "@/features/org-dialogs/hooks/use-dialog-review-notes";

const mutate = vi.hoisted(() => vi.fn());
vi.mock("@/features/org-dialogs/hooks/use-dialog-review-notes", () => ({
    useCreateCoachingNote: () => ({ mutate, reset: vi.fn() }),
}));

describe("отправка разбора", () => {
    it("отправляет общий комментарий и независимые замечания одним запросом", () => {
        const messages = [1, 4].map((index) => ({ index, role: "user", content: "Когда удобно?", timestamp: "" }));
        const props = { sessionId: "session", onRemove: vi.fn(), onSent: vi.fn() };
        function Composer({ selectedMessages }: { selectedMessages: typeof messages }) {
            return <ReviewNoteComposer {...props} createNote={useCreateCoachingNote()} selectedMessages={selectedMessages} />;
        }
        const { rerender } = render(<Composer selectedMessages={[]} />);
        const button = screen.getByRole("button", { name: "Отправить менеджеру" });
        expect(button).toBeDisabled();
        const general = screen.getByRole("textbox", { name: "Общий комментарий" });
        fireEvent.change(general, { target: { value: "Хороший разговор" } });
        fireEvent.click(button);
        expect(mutate).toHaveBeenLastCalledWith({
            sessionId: "session", messageComments: [], comment: "Хороший разговор",
        }, expect.anything());
        rerender(<Composer selectedMessages={messages} />);
        expect(button).toBeDisabled();
        for (const { index } of messages) {
            fireEvent.change(screen.getByRole("textbox", { name: `Комментарий к реплике № ${index}` }),
                { target: { value: `Замечание ${index}` } });
        }
        fireEvent.click(button);
        const messageComments = messages.map(({ index, content }) => ({
            messageIndex: index, quotedText: content, comment: `Замечание ${index}`,
        }));
        expect(mutate).toHaveBeenLastCalledWith({ sessionId: "session", messageComments, comment: "Хороший разговор" }, expect.anything());
        fireEvent.change(general, { target: { value: " " } });
        fireEvent.click(button);
        expect(mutate).toHaveBeenLastCalledWith({ sessionId: "session", messageComments, comment: "" }, expect.anything());
    });

    it("показывает текст старой практики без маркеров", () => {
        const { container } = render(<FeedbackTextPreview html="<p>[SUMMARY] Вопрос {SUMMARY} задан вовремя.</p>" />);
        expect(container.textContent).toBe("Вопрос задан вовремя.");
    });
});
