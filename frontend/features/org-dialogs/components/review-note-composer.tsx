"use client";

import { useState } from "react";
import { Button } from "@/shared/components/button";
import { Textarea } from "@/shared/components/input";
import type { DialogTranscriptMessage } from "@/features/org-dialogs/hooks/use-dialog-transcript";
import { useCreateCoachingNote } from "@/features/org-dialogs/hooks/use-dialog-review-notes";
import {
    buildQuotedText,
    describeSelectedRange,
    type TranscriptSelection,
} from "@/features/org-dialogs/lib/transcript-selection";

interface ReviewNoteComposerProps {
    sessionId: string;
    messages: DialogTranscriptMessage[];
    selection: TranscriptSelection | null;
    onClearSelection: () => void;
}

const SEND_FAILURE_MESSAGE = "Не удалось отправить заметку. Попробуйте ещё раз.";

export function ReviewNoteComposer({
    sessionId,
    messages,
    selection,
    onClearSelection,
}: ReviewNoteComposerProps) {
    const [comment, setComment] = useState("");
    const createCoachingNote = useCreateCoachingNote();

    const quotedText = buildQuotedText(messages, selection);
    const selectedRangeLabel = quotedText ? describeSelectedRange(selection) : null;
    const trimmedComment = comment.trim();
    const quoteTooLong = quotedText.length > 8000;
    const canSend = trimmedComment.length > 0 && !quoteTooLong;

    const send = () => {
        if (!canSend || createCoachingNote.isPending) return;

        createCoachingNote.mutate(
            {
                sessionId,
                quotedFromMessageIndex: selection && quotedText ? selection.fromIndex : null,
                quotedToMessageIndex: selection && quotedText ? selection.toIndex : null,
                quotedText: quotedText || null,
                comment: trimmedComment,
            },
            {
                onSuccess: () => {
                    setComment("");
                    onClearSelection();
                },
            }
        );
    };

    return (
        <section aria-labelledby="review-heading">
            <h2 id="review-heading" className="mb-2 text-lg font-bold text-ink">Разбор</h2>
            <div aria-live="polite">
                {selectedRangeLabel ? (
                    <div className="mb-4 rounded-xl border-l-4 border-primary bg-primary-soft px-3 py-2.5">
                        <div className="flex items-center justify-between gap-2 text-xs">
                            <span className="font-semibold text-primary-ink">В цитате: {selectedRangeLabel}</span>
                            <button type="button" onClick={onClearSelection} className="rounded px-2 py-1 text-ink-2 underline underline-offset-2">
                                Убрать цитату
                            </button>
                        </div>
                        <blockquote className="mt-1 max-h-40 overflow-auto whitespace-pre-wrap break-words text-sm text-ink-2">
                            {quotedText}
                        </blockquote>
                    </div>
                ) : (
                    <p className="mb-4 text-sm text-ink-3">
                        Напишите комментарий ко всему разговору.{messages.length > 0 && " Чтобы приложить фрагмент, нажмите «Цитировать» у нужной реплики."}
                    </p>
                )}
            </div>

            <Textarea
                label="Комментарий"
                id="review-comment"
                aria-label="Комментарий"
                disabled={createCoachingNote.isPending}
                maxLength={4000}
                required
                rows={4}
                value={comment}
                placeholder="Что получилось и что попробовать в следующий раз?"
                onChange={(changeEvent) => {
                    setComment(changeEvent.target.value);
                    if (createCoachingNote.isSuccess || createCoachingNote.isError) createCoachingNote.reset();
                }}
            />

            {(quoteTooLong || createCoachingNote.isError) && (
                <p role="alert" className="mt-2 text-sm" style={{ color: "var(--bad)" }}>
                    {quoteTooLong ? "Сократите цитату до 8000 символов или уберите её." : SEND_FAILURE_MESSAGE}
                </p>
            )}

            {createCoachingNote.isSuccess && (
                <p role="status" className="mt-2 text-sm text-good">Комментарий отправлен менеджеру.</p>
            )}
            <div className="mt-3">
                <Button
                    variant="primary"
                    onClick={send}
                    disabled={!canSend}
                    loading={createCoachingNote.isPending}
                >
                    Отправить менеджеру
                </Button>
            </div>
        </section>
    );
}
