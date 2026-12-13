export interface TranscriptSelection {
    indexes: number[];
    anchor: number | null;
}

export const EMPTY_SELECTION: TranscriptSelection = { indexes: [], anchor: null };

export function toggleTranscriptSelection(
    current: TranscriptSelection,
    messageIndex: number,
    extendRange: boolean,
    messages: { index: number }[]
): TranscriptSelection {
    const indexes = new Set(current.indexes);
    if (extendRange && current.anchor !== null) {
        const first = Math.min(current.anchor, messageIndex);
        const last = Math.max(current.anchor, messageIndex);
        for (const { index } of messages) {
            if (index >= first && index <= last) indexes.add(index);
        }
        return { indexes: [...indexes], anchor: current.anchor };
    }
    if (indexes.has(messageIndex)) indexes.delete(messageIndex);
    else indexes.add(messageIndex);
    return { indexes: [...indexes], anchor: indexes.has(messageIndex) ? messageIndex : null };
}

export function describeQuotedRange(from: number | null, to: number | null): string | null {
    if (from === null) return null;
    return to === null || from === to ? `реплика ${from}` : `реплики ${from}–${to}`;
}
