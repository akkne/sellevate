type Caption = { role: string; text?: string; content?: string };

export function withoutUnconfirmedTurn<T extends Caption>(captions: T[], transcript: string): T[] {
    const index = captions.length - (captions.at(-1)?.role === "assistant" ? 2 : 1);
    const pending = captions[index];
    if (pending?.role !== "user" || (pending.text ?? pending.content) !== transcript) return captions;
    return captions.slice(0, index);
}
