"use client";

import { useOrganizationWorkspace } from "@/features/org-shell/hooks/use-organization-workspace";
import { useParams, useRouter } from "next/navigation";
import { useMemo, useState } from "react";
import { ApiError } from "@/shared/api/api-client";
import { Button } from "@/shared/components/button";
import { Card, CardContent, CardHeader, CardSkeleton } from "@/shared/components/card";
import { ConfirmDialog } from "@/shared/components/confirm-dialog";
import { ErrorState } from "@/shared/components/error-state";
import { Icon } from "@/shared/components/icon";
import { TextInput } from "@/shared/components/input";
import { PageHeader } from "@/shared/components/page-header";
import { Skeleton } from "@/shared/components/skeleton";
import { ExerciseEditorModal } from "@/features/org-content-overrides/components/exercise-editor-modal";
import { ExerciseList } from "@/features/org-content-overrides/components/exercise-list";
import {
    useContentOverrides,
    useCreateContentOverride,
} from "@/features/org-content-overrides/hooks/use-content-overrides";
import {
    useAdminLessons,
    useCreateExercise,
    useDeleteExercise,
    useEnsureLessonDraft,
    useLessonAccuracy,
    useLessonExercises,
    useLessonVersions,
    usePublishLessonVersion,
    useReorderExercises,
    useUpdateExercise,
    useUpdateLessonTitle,
} from "@/features/org-content-overrides/hooks/use-lesson-editor";
import type { AdminExercise, WriteExerciseRequest } from "@/features/org-content-overrides/types/lesson-editor";
import { moveExerciseInList } from "@/features/org-content-overrides/utils/exercise-summary";
const BACK_LABEL = "Контент";

export default function OrganizationLessonEditorPage() {
    const workspace = useOrganizationWorkspace();
    const workspaceBackHref = `${workspace}/content`;
    const routeParameters = useParams<{ lessonId: string }>();
    const lessonId = routeParameters?.lessonId ?? "";
    const router = useRouter();

    const lessonsQuery = useAdminLessons();
    const overridesQuery = useContentOverrides();
    const versionsQuery = useLessonVersions(lessonId);
    const exercisesQuery = useLessonExercises(lessonId);
    const accuracyQuery = useLessonAccuracy(lessonId);

    const ensureDraft = useEnsureLessonDraft(lessonId);
    const publishVersion = usePublishLessonVersion(lessonId);
    const createExercise = useCreateExercise(lessonId);
    const updateExercise = useUpdateExercise(lessonId);
    const deleteExercise = useDeleteExercise(lessonId);
    const reorderExercises = useReorderExercises(lessonId);
    const updateLessonTitle = useUpdateLessonTitle(lessonId);
    const createOverride = useCreateContentOverride();

    const [editedExercise, setEditedExercise] = useState<AdminExercise | null>(null);
    const [isExerciseModalOpen, setIsExerciseModalOpen] = useState(false);
    const [exerciseToDelete, setExerciseToDelete] = useState<AdminExercise | null>(null);
    const [applyFailure, setApplyFailure] = useState(false);
    const [isEditableDespiteNotBeingAnOverride, setIsEditableDespiteNotBeingAnOverride] =
        useState(false);
    // Null means «не трогали»: the field then shows whatever the server last said, without an
    // effect racing a refetch to overwrite what is being typed.
    const [editedTitle, setEditedTitle] = useState<string | null>(null);
    const [writeFailure, setWriteFailure] = useState<string | null>(null);

    const lesson = useMemo(
        () => (lessonsQuery.data ?? []).find((candidate) => candidate.id === lessonId) ?? null,
        [lessonsQuery.data, lessonId]
    );

    const isOwnOverride = useMemo(
        () =>
            (overridesQuery.data ?? []).some(
                (override) => override.kind === "lessons" && override.overrideId === lessonId
            ),
        [overridesQuery.data, lessonId]
    );

    const isEditable = isOwnOverride || isEditableDespiteNotBeingAnOverride;

    const saving = ensureDraft.isPending || publishVersion.isPending || createExercise.isPending ||
        updateExercise.isPending || deleteExercise.isPending || reorderExercises.isPending || updateLessonTitle.isPending;
    const hasDraft = versionsQuery.data?.some(item => item.status === "draft");

    const exercises = useMemo(
        () => [...(exercisesQuery.data ?? [])].sort((left, right) => left.orderInLesson - right.orderInLesson),
        [exercisesQuery.data]
    );

    const applyChanges = async (changedExercises: boolean) => {
        setApplyFailure(false);
        try {
            await publishVersion.mutateAsync(changedExercises);
        } catch {
            setApplyFailure(true);
        }
    };

    const saveChanges = async (write: () => Promise<unknown>, changedExercises = false) => {
        setWriteFailure(null);
        try {
            await ensureDraft.mutateAsync();
            await write();
        } catch (error) {
            setWriteFailure(error instanceof ApiError && error.status === 403
                ? "Этот урок доступен только для чтения."
                : "Не удалось сохранить. Попробуйте ещё раз.");
            return false;
        }
        // The edit is already stored. A retry should only apply it, never repeat a creation.
        await applyChanges(changedExercises);
        return true;
    };

    const saveExercise = async (body: WriteExerciseRequest) => {
        const saved = await saveChanges(() =>
            editedExercise
                ? updateExercise.mutateAsync({ exerciseId: editedExercise.id, body })
                : createExercise.mutateAsync(body), true
        );

        if (saved) {
            setIsExerciseModalOpen(false);
            setEditedExercise(null);
        }
    };

    /**
     * Q-8 (`docs/NIGHT_AUDIT_QUESTIONS.md`). One request carrying the whole new order, applied in a
     * single write transaction, replacing the loop of one `PUT /admin/exercises/{id}` per moved row.
     * The loop persisted correctly when every call succeeded; when one failed partway through it
     * left the lesson with duplicated positions and this screen with no way to say what the
     * administrator had actually asked for. The route also wants every exercise of the lesson, not
     * only the moved ones, which is why nothing is filtered down to "changed" rows here any more.
     */
    const moveExercise = async (fromIndex: number, toIndex: number) => {
        const reordered = moveExerciseInList(exercises, fromIndex, toIndex);

        await saveChanges(() =>
            reorderExercises.mutateAsync(
                reordered.map((exercise) => ({
                    exerciseId: exercise.id,
                    orderInLesson: exercise.orderInLesson,
                }))
            )
        );
    };

    const makeOwnCopy = () => {
        createOverride.mutate(
            { kind: "lessons", baseId: lessonId },
            {
                onSuccess: (created) => router.replace(`${workspace}/content/lessons/${created.overrideId}`),
                onError: (error) => {
                    // 409 here means the lesson already belongs to this organization — a generated
                    // one, most likely. That is not a failure, it is the answer that unlocks editing.
                    if (error instanceof ApiError && error.status === 409) {
                        setIsEditableDespiteNotBeingAnOverride(true);
                        return;
                    }
                    setWriteFailure("Не удалось подготовить урок для команды. Попробуйте ещё раз.");
                },
            }
        );
    };

    if (lessonsQuery.isLoading || versionsQuery.isLoading || exercisesQuery.isLoading) {
        return (
            <>
                <PageHeader title="Урок" backHref={workspaceBackHref} backLabel={BACK_LABEL} />
                <Skeleton height={28} width={280} />
                <div className="mt-6">
                    <CardSkeleton lines={5} showHeader={false} />
                </div>
            </>
        );
    }

    if (lessonsQuery.isError || versionsQuery.isError || exercisesQuery.isError) {
        return (
            <>
                <PageHeader title="Урок" backHref={workspaceBackHref} backLabel={BACK_LABEL} />
                <ErrorState
                    message="Не удалось открыть урок."
                    onRetry={() => {
                        void lessonsQuery.refetch();
                        void versionsQuery.refetch();
                        void exercisesQuery.refetch();
                    }}
                />
            </>
        );
    }

    if (!lesson) {
        return (
            <>
                <PageHeader title="Урок" backHref={workspaceBackHref} backLabel={BACK_LABEL} />
                <ErrorState
                    title="Урок не найден"
                    message="Такого урока нет в вашей библиотеке. Возможно, ссылка устарела."
                />
            </>
        );
    }

    const statistics = accuracyQuery.data && [
        accuracyQuery.data.unversionedAttempts,
        ...accuracyQuery.data.segments.map(segment => segment.statistics),
    ];
    const attempts = statistics?.reduce((total, item) => total + item.attemptCount, 0) ?? 0;
    const correct = statistics?.reduce((total, item) => total + item.correctAttemptCount, 0) ?? 0;
    const titleDraft = editedTitle ?? lesson.title;

    return (
        <>
            <button
                type="button"
                onClick={() => router.push(workspaceBackHref)}
                className="mb-3 inline-flex items-center gap-1.5 text-xs text-ink-3 transition-colors hover:text-ink"
            >
                <Icon name="arrow-left" size="sm" />
                {BACK_LABEL}
            </button>

            <PageHeader
                title={lesson.title}
                subtitle={lesson.topicTitle}
            />

            {(hasDraft || applyFailure) && !saving && (
                <div className="mb-4 flex flex-wrap items-center gap-3">
                    <p role="status" className="text-sm text-ink-2">
                        {applyFailure ? "Правки сохранены. Пока не удалось применить их для команды." : "В уроке есть правки, которые можно применить для команды."}
                    </p>
                    <Button variant="outline" onClick={() => void applyChanges(true)}>Применить изменения</Button>
                </div>
            )}

            {!isEditable && (
                <div
                    role="status"
                    className="mb-6 flex flex-wrap items-start gap-3 rounded-2xl p-4"
                    style={{ background: "var(--bg-2)" }}
                >
                    <Icon name="lock" size="md" style={{ flexShrink: 0, marginTop: 2 }} />
                    <div className="min-w-0 flex-1">
                        <h2 className="text-sm font-medium text-ink">Урок из общей библиотеки</h2>
                        <p className="mt-1 text-sm text-ink-2">
                            Чтобы изменить этот урок для команды, создайте копию. Дальше её можно редактировать самостоятельно.
                        </p>
                    </div>
                    <Button variant="primary" onClick={makeOwnCopy} disabled={createOverride.isPending}>
                        {createOverride.isPending ? "Создаём…" : "Редактировать для команды"}
                    </Button>
                </div>
            )}

            {writeFailure && (
                <p className="mb-4 text-sm text-bad" role="alert">
                    {writeFailure}
                </p>
            )}

            <fieldset disabled={saving} className="contents">
            {isEditable && (
                <Card className="mb-6">
                    <CardContent>
                        <div className="flex flex-wrap items-end gap-3">
                            <div className="min-w-[240px] flex-1">
                                <TextInput
                                    label="Название урока"
                                    value={titleDraft}
                                    onChange={(changeEvent) => setEditedTitle(changeEvent.target.value)}
                                />
                            </div>
                            <Button
                                variant="secondary"
                                disabled={
                                    updateLessonTitle.isPending ||
                                    titleDraft.trim().length === 0 ||
                                    titleDraft === lesson.title
                                }
                                onClick={() =>
                                    void saveChanges(() =>
                                        updateLessonTitle.mutateAsync({
                                            title: titleDraft.trim(),
                                            orderInTopic: lesson.orderInTopic,
                                        })
                                    ).then((saved) => {
                                        if (saved) setEditedTitle(null);
                                    })
                                }
                            >
                                Сохранить название
                            </Button>
                        </div>
                    </CardContent>
                </Card>
            )}

            <Card className="mb-6">
                <CardHeader
                    title={`Упражнения (${exercises.length})`}
                    action={
                        isEditable && exercises.length > 0 ? (
                            <Button
                                variant="secondary"
                                onClick={() => {
                                    setEditedExercise(null);
                                    setIsExerciseModalOpen(true);
                                }}
                            >
                                + упражнение
                            </Button>
                        ) : undefined
                    }
                />
                <CardContent>
                    <ExerciseList
                        exercises={exercises}
                        readOnly={!isEditable}
                        isReordering={saving}
                        onAdd={() => {
                            setEditedExercise(null);
                            setIsExerciseModalOpen(true);
                        }}
                        onEdit={(exercise) => {
                            setEditedExercise(exercise);
                            setIsExerciseModalOpen(true);
                        }}
                        onDelete={setExerciseToDelete}
                        onMove={(fromIndex, toIndex) => void moveExercise(fromIndex, toIndex)}
                    />
                </CardContent>
            </Card>

            <Card>
                <CardHeader title="Точность ответов" />
                <CardContent>
                    {accuracyQuery.isLoading && <Skeleton height={160} />}
                    {accuracyQuery.isError && (
                        <ErrorState
                            compact
                            message="Не удалось загрузить точность ответов."
                            onRetry={() => void accuracyQuery.refetch()}
                        />
                    )}
                    {statistics && <p className="text-sm text-ink-2">
                        {attempts ? `Верных ответов: ${correct} из ${attempts} (${Math.round(correct * 100 / attempts)}%)` : "У команды пока нет ответов на этот урок."}
                    </p>}
                </CardContent>
            </Card>

            <ExerciseEditorModal
                open={isExerciseModalOpen}
                exercise={editedExercise}
                nextOrderInLesson={exercises.length + 1}
                isPending={saving}
                failureMessage={writeFailure}
                onCancel={() => {
                    setIsExerciseModalOpen(false);
                    setEditedExercise(null);
                }}
                onSave={(body) => void saveExercise(body)}
            />

            <ConfirmDialog
                open={exerciseToDelete !== null}
                title="Удалить упражнение?"
                body="Оно исчезнет из урока. Результаты команды сохранятся."
                confirmLabel="Удалить"
                tone="danger"
                isPending={saving}
                onCancel={() => setExerciseToDelete(null)}
                onConfirm={() => {
                    const exercise = exerciseToDelete;
                    if (!exercise) return;
                    void saveChanges(() => deleteExercise.mutateAsync(exercise.id), true).then((deleted) => {
                        if (deleted) setExerciseToDelete(null);
                    });
                }}
            />
            </fieldset>
        </>
    );
}
