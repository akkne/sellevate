"use client";

import { useState } from "react";
import { Button } from "@/shared/components/button";
import { Textarea } from "@/shared/components/input";
import type { DialogTranscriptMessage } from "@/features/org-dialogs/hooks/use-dialog-transcript";
import type { useCreateCoachingNote } from "@/features/org-dialogs/hooks/use-dialog-review-notes";

interface ReviewNoteComposerProps {
    sessionId: string;
    selectedMessages: DialogTranscriptMessage[];
    onRemove: (index: number) => void;
    onSent: () => void;
    createNote: ReturnType<typeof useCreateCoachingNote>;
}

export function ReviewNoteComposer({ sessionId, selectedMessages, onRemove, onSent, createNote }: ReviewNoteComposerProps) {
    const [general, setGeneral] = useState("");
    const [drafts, setDrafts] = useState<Record<number, string>>({});
    const messageComments = selectedMessages.map(({ index, content }) => ({
        messageIndex: index,
        quotedText: content.trim(),
        comment: drafts[index]?.trim() ?? "",
    }));
    const oversizedQuote = messageComments.some(({ quotedText }) => quotedText.length > 8000);
    const missingComment = messageComments.some(({ comment }) => !comment);
    const canSend = (general.trim() || messageComments.length > 0) && !missingComment && !oversizedQuote;

    const send = () => {
        if (!canSend || createNote.isPending) return;
        createNote.mutate({ sessionId, comment: general.trim(), messageComments }, {
            onSuccess: () => {
                setGeneral("");
                setDrafts({});
                onSent();
            },
        });
    };

    return (
        <section aria-labelledby="review-heading">
            <h2 id="review-heading" className="mb-3 text-lg font-bold text-ink">Разбор</h2>
            <fieldset disabled={createNote.isPending} className="space-y-4">
                <Textarea id="review-comment" label="Общий комментарий" aria-label="Общий комментарий"
                    value={general} rows={3} maxLength={4000} placeholder="Что получилось и над чем поработать?"
                    onChange={(event) => { setGeneral(event.target.value); createNote.reset(); }} />
                {selectedMessages.length === 0 && (
                    <p className="text-sm text-ink-3">Чтобы прокомментировать конкретные слова, выберите реплику в разговоре.</p>
                )}
                {selectedMessages.map(({ index, content }) => {
                    const label = `Комментарий к реплике № ${index}`;
                    return (
                        <div key={index} className="space-y-2 border-t border-line pt-3">
                            <div className="flex items-center justify-between gap-2">
                                <span className="text-xs font-semibold text-primary-ink">Реплика № {index}</span>
                                <button type="button" className="rounded px-2 py-1 text-xs text-ink-3 underline"
                                    aria-label={`Убрать реплику № ${index}`} onClick={() => onRemove(index)}>Убрать</button>
                            </div>
                            <blockquote className="max-h-32 overflow-auto whitespace-pre-wrap break-words border-l-2 border-primary pl-3 text-sm text-ink-2">{content}</blockquote>
                            <Textarea label={label} aria-label={label} maxLength={4000} rows={2} value={drafts[index] ?? ""}
                                onChange={(event) => {
                                    const value = event.target.value;
                                    setDrafts((previous) => ({ ...previous, [index]: value }));
                                    createNote.reset();
                                }} />
                        </div>
                    );
                })}
            </fieldset>
            {missingComment && <p className="mt-2 text-sm text-ink-3">Добавьте комментарий к каждой выбранной реплике или уберите её из разбора.</p>}
            {oversizedQuote && <p role="alert" className="mt-2 text-sm text-bad">В цитате может быть до 8000 символов. Уберите слишком длинную реплику.</p>}
            {createNote.isError && <p role="alert" className="mt-2 text-sm text-bad">Не удалось отправить разбор. Попробуйте ещё раз.</p>}
            {createNote.isSuccess && <p role="status" className="mt-2 text-sm text-good">Разбор отправлен менеджеру.</p>}
            <Button className="mt-3" variant="primary" onClick={send} disabled={!canSend} loading={createNote.isPending}>
                Отправить менеджеру
            </Button>
        </section>
    );
}
