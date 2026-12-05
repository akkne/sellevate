"use client";

import { useInterfaceText } from "@/shared/hooks/use-interface-text";
import { useOrganizationWorkspace } from "@/features/org-shell/hooks/use-organization-workspace";
import { Suspense, useState } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import { Button } from "@/shared/components/button";
import { Chip } from "@/shared/components/chip";
import { DataTable, type Column } from "@/shared/components/data-table";
import { EmptyState } from "@/shared/components/empty-state";
import { ErrorState } from "@/shared/components/error-state";
import { WorkspacePageHeader as PageHeader } from "@/features/org-shell/components/workspace-page-header";
import { StartGenerationModal } from "@/features/org-content-generation/components/start-generation-modal";
import {
    CONTENT_GENERATION_STATUS_FILTER_ORDER,
    describeJobStatus,
    describeRunOrigin,
    jobStatusTone,
} from "@/features/org-content-generation/constants/generation-dictionary";
import {
    useContentGenerationJobs,
    useStartContentGeneration,
} from "@/features/org-content-generation/hooks/use-content-generation";
import { describeContentGenerationFailure } from "@/features/org-content-generation/utils/api-failure";
import { firstSufficiencyGapMessage } from "@/features/org-content-generation/utils/job-state";
import { formatRunTimestamp } from "@/features/org-content-generation/utils/queue-copy";
import type { ContentGenerationJobSummary } from "@/features/org-content-generation/types/content-generation";

/** `?new=1` is how O9's «Сделать урок из материалов» opens the form on arrival. */
const OPEN_START_FORM_PARAMETER = "new";

function GenerationRunsContent() {
    const text = useInterfaceText();
    const workspace = useOrganizationWorkspace();
    const router = useRouter();
    const searchParameters = useSearchParams();

    const [statusFilter, setStatusFilter] = useState<string | null>(null);
    /**
     * Read once, at mount, rather than watched: the parameter is a hand-off from O9's button, not a
     * piece of state the address bar owns. Watching it would reopen the form every time the router
     * re-renders after the РОП closed it.
     */
    const [isStartModalOpen, setIsStartModalOpen] = useState(
        () => searchParameters.get(OPEN_START_FORM_PARAMETER) === "1"
    );

    const { data: runs, isLoading, isError, refetch } = useContentGenerationJobs(statusFilter);
    const startGeneration = useStartContentGeneration();

    /**
     * O-9 (docs/AUDIT_PROD.md): closing the modal has to drop `?new=1` too, or a reload — or even
     * just the back button — reopens a form the РОП just closed. Only replaces when the parameter
     * is actually there, so closing a modal opened by the button (no query string to begin with)
     * doesn't add a needless history entry.
     */
    const closeStartModal = () => {
        setIsStartModalOpen(false);
        if (searchParameters.has(OPEN_START_FORM_PARAMETER)) {
            router.replace(`${workspace}/content/generation`);
        }
    };

    const columns: Column<ContentGenerationJobSummary>[] = [
        {
            key: "title",
            header: text("Название", "Title"),
            render: (run) => {
                const refusalHeadline = firstSufficiencyGapMessage(run.insufficiency);

                return (
                    <div className="min-w-0">
                        <p className="font-medium text-ink">{run.title}</p>
                        {refusalHeadline && (
                            <p className="mt-0.5 text-xs text-ink-3">{refusalHeadline}</p>
                        )}
                        {!refusalHeadline && run.failureReason && (
                            <p className="mt-0.5 text-xs text-ink-3">{run.failureReason}</p>
                        )}
                    </div>
                );
            },
        },
        {
            key: "status",
            header: text("Статус", "Status"),
            render: (run) => (
                <Chip tone={jobStatusTone(run.status)} size="sm">
                    {describeJobStatus(run.status, text)}
                </Chip>
            ),
        },
        {
            key: "origin",
            header: text("Откуда", "Source"),
            render: (run) => (
                <span className="text-xs text-ink-3">{describeRunOrigin(run.gapSourceRef, text)}</span>
            ),
        },
        {
            key: "exercises",
            header: text("Упражнений", "Exercises"),
            align: "right",
            render: (run) => (
                <span className="mono text-ink-2">
                    {run.producedLessonId ? run.producedExerciseCount : "—"}
                </span>
            ),
        },
        {
            key: "createdAt",
            header: text("Создан", "Created"),
            align: "right",
            render: (run) => (
                <span className="mono text-xs text-ink-3">{formatRunTimestamp(run.createdAt, text)}</span>
            ),
        },
    ];

    const handleStart = (request: { title: string; material: string }) => {
        startGeneration.mutate(request, {
            onSuccess: (job) => {
                setIsStartModalOpen(false);
                router.push(`${workspace}/content/generation/${job.id}`);
            },
        });
    };

    return (
        <>
            <PageHeader
                title={text("Прогоны генерации", "Lesson generation")}
                subtitle={text("Материал → структура, которую вы подтверждаете → упражнения. Ничего не генерируется, пока вы не сказали «всё верно».", "Upload materials, review the proposed outline, then generate exercises.")}
                backHref={`${workspace}/content`}
                backLabel={text("Контент", "Content")}
                action={
                    <Button
                        variant="primary"
                        size="md"
                        onClick={() => setIsStartModalOpen(true)}
                        iconLeft="plus"
                    >{text("Сделать урок из материалов", "Create a lesson from materials")}</Button>
                }
            />

            <div className="mb-4 flex flex-wrap items-center gap-2">
                <Chip
                    tone="neutral"
                    size="sm"
                    active={statusFilter === null}
                    onClick={() => setStatusFilter(null)}
                >{text("Все", "All")}</Chip>
                {CONTENT_GENERATION_STATUS_FILTER_ORDER.map((status) => (
                    <Chip
                        key={status}
                        tone="neutral"
                        size="sm"
                        active={statusFilter === status}
                        onClick={() => setStatusFilter(status)}
                    >
                        {describeJobStatus(status, text)}
                    </Chip>
                ))}
            </div>

            {isError ? (
                <ErrorState
                    title={text("Не удалось загрузить прогоны", "Couldn’t load runs")}
                    message={text("Проверьте подключение и попробуйте снова.", "Check your connection and try again.")}
                    onRetry={() => refetch()}
                />
            ) : (
                <DataTable
                    columns={columns}
                    rows={runs ?? []}
                    rowKey={(run) => run.id}
                    isLoading={isLoading}
                    onRowClick={(run) => router.push(`${workspace}/content/generation/${run.id}`)}
                    empty={
                        <EmptyState
                            icon="layers"
                            title={
                                statusFilter === null
                                    ? text("Прогонов ещё не было", "No generation runs yet")
                                    : text("В этом статусе прогонов нет", "No runs with this status")
                            }
                            description={
                                statusFilter === null
                                    ? text("Загрузите материалы внутреннего тренинга — ИИ разберёт их, покажет структуру, вы её поправите, и только потом появятся упражнения.", "Upload workshop materials to see an outline. You can edit it before generating exercises.")
                                    : text("Снимите фильтр, чтобы увидеть остальные прогоны.", "Clear the filter to see other runs.")
                            }
                            action={
                                statusFilter === null ? (
                                    <Button
                                        variant="primary"
                                        size="md"
                                        onClick={() => setIsStartModalOpen(true)}
                                    >{text("Сделать урок из материалов", "Create a lesson from materials")}</Button>
                                ) : undefined
                            }
                        />
                    }
                />
            )}

            {/* Mounted only while open, so a cancelled draft is gone rather than reset by hand. */}
            {isStartModalOpen && (
                <StartGenerationModal
                    onClose={closeStartModal}
                    onStart={handleStart}
                    isPending={startGeneration.isPending}
                    startErrorMessage={
                        startGeneration.isError
                            ? describeContentGenerationFailure(startGeneration.error, "start")
                            : null
                    }
                />
            )}
        </>
    );
}

/**
 * O10 «Прогоны генерации» (docs/product/team.md §2 O10).
 *
 * A refused run prints its first gap **in the row**: `ContentGenerationJobSummaryDto` carries the
 * refusal specifically so this list can, and without it every refused run costs a trip inside to
 * find out what it wants.
 */
export default function GenerationRunsPage() {
    return (
        <Suspense fallback={null}>
            <GenerationRunsContent />
        </Suspense>
    );
}
