"use client";

import { useState } from "react";
import { useGuidebookCopy } from "@/features/skills/constants/guidebook-copy";
import { Button } from "@/shared/components/button";
import { Modal } from "@/shared/components/modal";
import { Wordmark } from "@/shared/components/wordmark";

export function LessonHomeButton({ onGoHome, disabled = false }: { onGoHome: () => void; disabled?: boolean }) {
    const copy = useGuidebookCopy();
    const [confirming, setConfirming] = useState(false);

    return (
        // Keep lesson shortcuts from handling keystrokes on the logo or in the dialog.
        <div className="shrink-0" onKeyDown={(event) => event.stopPropagation()}>
            <button
                type="button"
                className="flex min-h-11 cursor-pointer items-center rounded-lg px-1 hover:bg-bg-2 focus-visible:outline-2 focus-visible:outline-primary disabled:cursor-default disabled:opacity-50"
                aria-label={copy.lessonHome}
                aria-haspopup="dialog"
                disabled={disabled}
                onClick={() => setConfirming(true)}
            >
                <Wordmark size={24} />
            </button>
            <Modal
                open={confirming}
                onClose={() => setConfirming(false)}
                title={copy.confirmHome}
                closeLabel={copy.stayInLesson}
                size="sm"
                footer={
                    <>
                        <Button variant="ghost" onClick={() => setConfirming(false)}>{copy.stay}</Button>
                        <Button onClick={onGoHome}>{copy.goHome}</Button>
                    </>
                }
            >
                {copy.lessonRestart}
            </Modal>
        </div>
    );
}
