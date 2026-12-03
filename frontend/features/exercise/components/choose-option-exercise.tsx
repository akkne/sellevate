"use client";

import { useState } from "react";
import type { ExerciseSubmissionResult } from "@/features/exercise/hooks/use-lesson";
import { useKeyboardControls } from "@/shared/hooks/use-keyboard-controls";
import { Icon } from "@/shared/components/icon";
import { ExerciseResultBanner } from "./exercise-result-banner";
import { ExerciseActionFooter } from "./exercise-action-footer";
import { StudioExercisePrompt } from "./studio-exercise-prompt";
import styles from "./studio-exercises.module.css";

interface ChooseOptionContent {
    situation: string;
    options: Array<{ text: string; is_correct: boolean }>;
    explanation?: string;
}

interface ChooseOptionExerciseProps {
    content: ChooseOptionContent;
    studio?: boolean;
    english?: boolean;
    onSubmit: (answer: { selectedOptionIndex: number }) => void;
    onSkip?: () => void;
    onContinue?: () => void;
    isSubmitting: boolean;
    submittedResult?: ExerciseSubmissionResult | null;
    submitError?: Error | null;
}

export function ChooseOptionExercise({
    content,
    studio = false,
    english = false,
    onSubmit,
    onSkip,
    onContinue,
    isSubmitting,
    submittedResult,
    submitError,
}: ChooseOptionExerciseProps) {
    const [selectedOptionIndex, setSelectedOptionIndex] = useState<number | null>(null);

    const isAnswered = submittedResult !== null && submittedResult !== undefined;

    // X-6: the learner content strips `is_correct`, so which option was right can only come from
    // the submission result (docs/AUDIT_PROD.md X-6, docs/api-schema.md `correctAnswer`).
    const correctOptionIndex = submittedResult?.correctAnswer?.correctOptionIndex ?? null;

    useKeyboardControls({
        optionCount: content.options.length,
        onSelectOption: (index) => {
            if (!isAnswered) setSelectedOptionIndex(index);
        },
        onSubmit: () => {
            if (selectedOptionIndex !== null && !isSubmitting) {
                onSubmit({ selectedOptionIndex });
            }
        },
        onContinue: () => onContinue?.(),
        isAnswered,
        disabled: isSubmitting,
        selectionShortcutsOnly: studio,
    });

    return (
        <div className={studio ? styles.exercise : undefined} style={{ display: "flex", flexDirection: "column", gap: 24 }}>
            {studio ? (
                <StudioExercisePrompt text={content.situation} english={english} />
            ) : (
                <>
                    <div><span className="ex-chip ex-chip--choice">Выбери ответ</span></div>
                    {content.situation && (
                        <p className="m-0 whitespace-pre-line rounded-2xl border border-line bg-surface px-5 py-4 leading-relaxed text-ink">
                            {content.situation}
                        </p>
                    )}
                    <h2 className="h3" style={{ margin: 0, lineHeight: 1.3 }}>Выбери лучший ответ:</h2>
                </>
            )}

            <div className="col gap-3">
                {content.options.map((option, optionIndex) => {
                    const isSelected = selectedOptionIndex === optionIndex;
                    const isCorrectOption = correctOptionIndex === optionIndex;
                    const showCorrect = isAnswered && !submittedResult?.isCorrect && isCorrectOption;
                    const showWrong = isAnswered && isSelected && !submittedResult?.isCorrect;
                    const showSuccess = isAnswered && isSelected && submittedResult?.isCorrect;

                    let cls = "opt";
                    if (showSuccess || showCorrect) cls += " correct";
                    else if (showWrong) cls += " wrong";
                    else if (isAnswered) cls += " dim";
                    else if (isSelected) cls += " sel";

                    return (
                        <button
                            key={optionIndex}
                            className={cls}
                            onClick={() => {
                                if (!isAnswered) setSelectedOptionIndex(optionIndex);
                            }}
                            aria-pressed={studio ? isSelected : undefined}
                            disabled={isAnswered || (studio && isSubmitting)}
                        >
                            <span className="opt-key" aria-hidden={studio || undefined}>{studio ? optionIndex + 1 : String.fromCharCode(1040 + optionIndex)}</span>
                            <span className="opt-text">{option.text}</span>
                            {(showSuccess || showCorrect) && (
                                <Icon name="check" size={20} style={{ color: "var(--success)", flex: "none" }} />
                            )}
                            {showWrong && (
                                <Icon name="close" size={20} style={{ color: "var(--heart)", flex: "none" }} />
                            )}
                        </button>
                    );
                })}
            </div>

            {/* Footer */}
            {isAnswered ? (
                <ExerciseResultBanner
                    english={english}
                    isCorrect={submittedResult.isCorrect}
                    score={submittedResult.score}
                    explanation={submittedResult.explanation ?? null}
                    aiFeedback={submittedResult.aiFeedback ?? null}
                    onContinue={onContinue ?? (() => {})}
                    userAnswer={selectedOptionIndex !== null ? content.options[selectedOptionIndex]?.text ?? null : null}
                    correctAnswer={correctOptionIndex !== null ? content.options[correctOptionIndex]?.text ?? null : null}
                />
            ) : (
                <ExerciseActionFooter
                    english={english}
                    onSkip={onSkip}
                    onSubmit={() => {
                        if (selectedOptionIndex !== null) onSubmit({ selectedOptionIndex });
                    }}
                    canSubmit={selectedOptionIndex !== null}
                    isSubmitting={isSubmitting}
                    submitError={submitError}
                    keyboardHint={studio
                        ? `1–${content.options.length} ${english ? "to choose · Enter to check" : "выбор · Enter — проверить"}`
                        : "1–4 выбор · Enter — проверить"}
                />
            )}
        </div>
    );
}
