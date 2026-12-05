"use client";

import { useInterfaceText } from "@/shared/hooks/use-interface-text";
import { Button, IconButton } from "@/shared/components/button";
import { EmptyState } from "@/shared/components/empty-state";
import { describeExerciseType, summarizeExerciseContent } from "../utils/exercise-summary";
import type { AdminExercise } from "../types/lesson-editor";

interface ExerciseListProps {
    exercises: AdminExercise[];
    readOnly: boolean;
    onEdit: (exercise: AdminExercise) => void;
    onDelete: (exercise: AdminExercise) => void;
    onMove: (fromIndex: number, toIndex: number) => void;
    onAdd: () => void;
    isReordering: boolean;
}

/**
 * The body of a lesson is its exercises — the lesson row itself carries only a title
 * (docs/product/generation.md §0), so this list is what «редактировать урок» actually means.
 *
 * Reordering is two buttons rather than a drag surface. It is now one atomic write per move
 * (`PUT /admin/lessons/{lessonId}/exercises/reorder`, Q-8), so the original reason — every move
 * being a fan of separate writes that a drag surface would misrepresent — no longer applies; the
 * buttons stay because a discrete "move one step, see it saved" is honest about a round trip
 * happening, which a drag that snaps back on failure is not.
 */
export function ExerciseList({
    exercises,
    readOnly,
    onEdit,
    onDelete,
    onMove,
    onAdd,
    isReordering,
}: ExerciseListProps) {
    const text = useInterfaceText();
    if (exercises.length === 0) {
        return (
            <EmptyState
                icon="layers"
                title={text("В уроке пока нет упражнений", "No exercises in this lesson")}
                description={
                    readOnly
                        ? text("Это урок из общей библиотеки — упражнения в нём появятся, когда их добавит Sellevate.", "Sellevate maintains the exercises in this shared library lesson.")
                        : text("Добавьте первое: именно упражнения команда и решает, у самого урока текста нет.", "Add the first exercise for your team to practice.")
                }
                action={
                    readOnly ? undefined : (
                        <Button variant="primary" onClick={onAdd}>{text("+ упражнение", "+ Add exercise")}</Button>
                    )
                }
            />
        );
    }

    return (
        <div className="flex flex-col gap-2">
            {exercises.map((exercise, index) => {
                const preview = summarizeExerciseContent(exercise.type, exercise.content);

                return (
                    <div
                        key={exercise.id}
                        className="flex items-center gap-3 rounded-xl border border-line px-3 py-2.5"
                    >
                        <span
                            className="w-6 shrink-0 text-right text-sm text-ink-3"
                            style={{ fontFamily: "var(--font-mono)" }}
                        >
                            {index + 1}
                        </span>
                        <div className="min-w-0 flex-1">
                            <p className="truncate text-sm text-ink">
                                {describeExerciseType(exercise.type, text)}
                                {preview && <span className="text-ink-3"> · {preview}</span>}
                            </p>
                        </div>
                        {!readOnly && (
                            <div className="flex shrink-0 items-center gap-1">
                                <IconButton
                                    icon="arrow-up"
                                    aria-label={text("Выше", "Move up")}
                                    variant="ghost"
                                    size="sm"
                                    disabled={index === 0 || isReordering}
                                    onClick={() => onMove(index, index - 1)}
                                />
                                <IconButton
                                    icon="chevron-down"
                                    aria-label={text("Ниже", "Move down")}
                                    variant="ghost"
                                    size="sm"
                                    disabled={index === exercises.length - 1 || isReordering}
                                    onClick={() => onMove(index, index + 1)}
                                />
                                <IconButton
                                    icon="edit"
                                    aria-label={text("Править", "Edit")}
                                    variant="ghost"
                                    size="sm"
                                    onClick={() => onEdit(exercise)}
                                />
                                <IconButton
                                    icon="delete"
                                    aria-label={text("Удалить", "Delete")}
                                    variant="ghost"
                                    size="sm"
                                    onClick={() => onDelete(exercise)}
                                />
                            </div>
                        )}
                    </div>
                );
            })}
        </div>
    );
}
