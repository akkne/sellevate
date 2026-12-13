import { describe, expect, it } from "vitest";
import { describeQuotedRange, EMPTY_SELECTION, toggleTranscriptSelection } from "@/features/org-dialogs/lib/transcript-selection";

const messages = [0, 1, 2, 4].map((index) => ({ index }));

describe("выбор реплик", () => {
    it("выбирает и снимает отдельные реплики по серверному индексу", () => {
        const first = toggleTranscriptSelection(EMPTY_SELECTION, 0, false, messages);
        const several = toggleTranscriptSelection(first, 4, false, messages);
        expect(several.indexes).toEqual([0, 4]);
        expect(toggleTranscriptSelection(several, 0, false, messages).indexes).toEqual([4]);
    });

    it("добавляет диапазон через Shift к уже выбранным репликам", () => {
        const current = { indexes: [0, 4], anchor: 4 };
        const selection = toggleTranscriptSelection(current, 1, true, messages);
        expect(selection.indexes.sort()).toEqual([0, 1, 2, 4]);
        expect(current.indexes).toEqual([0, 4]);
    });

    it("сохраняет подписи для старых цитат", () => {
        expect(describeQuotedRange(5, 6)).toBe("реплики 5–6");
        expect(describeQuotedRange(5, null)).toBe("реплика 5");
        expect(describeQuotedRange(null, null)).toBeNull();
    });
});
