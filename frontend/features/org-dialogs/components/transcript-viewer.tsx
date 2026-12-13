"use client";

import type { DialogTranscriptMessage } from "@/features/org-dialogs/hooks/use-dialog-transcript";
interface TranscriptViewerProps {
    messages: DialogTranscriptMessage[];
    /** The manager's name, used as the speaker label for their own lines. */
    managerLabel: string;
    selectedIndexes: number[];
    disabled: boolean;
    onMessageClick: (messageIndex: number, isRangeExtension: boolean) => void;
}

/** `DialogMessageRoles.Assistant` is the roleplay client; everything else is the person training. */
const CLIENT_ROLE = "assistant";

/**
 * The left column of O6: the conversation, with the fragment the note will quote selected in it.
 *
 * Every line carries the server's `index` and is keyed and reported by it, never by its position
 * in the array — the same sentence said twice has to stay separately quotable
 * (`AdminDialogTranscriptMessageDto`).
 *
 * A line is a button: clicking selects it, clicking it again clears the selection, and
 * shift+clicking stretches the selection to it. Buttons rather than a text selection because the
 * quote travels as indexes plus a copied string, and a browser text range cannot say which lines
 * it crossed.
 */
export function TranscriptViewer({
    messages,
    managerLabel,
    selectedIndexes,
    disabled,
    onMessageClick,
}: TranscriptViewerProps) {
    return (
        <section aria-labelledby="transcript-heading">
            <h2 id="transcript-heading" className="mb-1 text-lg font-bold text-ink">Реплики</h2>
            <p className="mb-4 text-sm text-ink-3">
                Нажмите на реплику, чтобы добавить её в разбор. Для нескольких подряд удерживайте Shift и выберите последнюю.
            </p>
            <ol className="flex flex-col gap-2">
                {messages.map((message) => {
                    const isSelected = selectedIndexes.includes(message.index);
                    const speaker = message.role === CLIENT_ROLE ? "Клиент" : managerLabel;
                    return (
                        <li key={message.index}>
                            <button
                                type="button"
                                disabled={disabled || !message.content.trim()}
                                aria-pressed={isSelected}
                                onClick={(event) => onMessageClick(message.index, event.shiftKey)}
                                className="w-full rounded-xl border border-line bg-surface px-3 py-2.5 text-left hover:border-line-strong focus-visible:outline-primary aria-pressed:border-primary aria-pressed:bg-primary-soft"
                            >
                                <span className="flex items-baseline justify-between gap-2 text-xs">
                                    <span className="font-semibold text-ink-2">{speaker} <span className="ml-1 font-normal text-ink-3">№ {message.index}</span></span>
                                    <span className="shrink-0 text-primary-ink">{isSelected ? "✓ В разборе" : "В разбор"}</span>
                                </span>
                                <span className="mt-1 block whitespace-pre-wrap break-words text-sm text-ink">{message.content}</span>
                            </button>
                        </li>
                    );
                })}
            </ol>
            {selectedIndexes.length > 0 && (
                <a href="#review-comment" className="mt-3 inline-block rounded py-1 text-sm font-semibold text-primary-ink underline underline-offset-2">
                    Перейти к комментарию
                </a>
            )}
        </section>
    );
}
