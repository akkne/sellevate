"use client";

import { useInterfaceText } from "@/shared/hooks/use-interface-text";
import { useOrganizationWorkspace } from "@/features/org-shell/hooks/use-organization-workspace";
import { useMemo, useState } from "react";
import { useRouter } from "next/navigation";
import { Button } from "@/shared/components/button";
import { Chip } from "@/shared/components/chip";
import { DataTable, type Column } from "@/shared/components/data-table";
import { EmptyState } from "@/shared/components/empty-state";
import { ErrorState } from "@/shared/components/error-state";
import { WorkspacePageHeader as PageHeader } from "@/features/org-shell/components/workspace-page-header";
import { Tabs } from "@/shared/components/tabs";
import { getStageMeta } from "@/features/skills/constants/skill-stages";
import { useSkillStages } from "@/features/skills/hooks/use-skill-tree";
import { StartAdaptationDialog } from "@/features/org-content-adaptation/components/start-adaptation-dialog";
import {
    ADAPTATION_MODE_LABELS,
    describeAdaptationMode,
    describeAdaptationModeShort,
    describeJobStatus,
    jobStatusTone,
} from "@/features/org-content-adaptation/constants/adaptation-dictionary";
import { useContentAdaptationJobs } from "@/features/org-content-adaptation/hooks/use-content-adaptations";
import type {
    ContentAdaptationJobSummary,
    ContentAdaptationMode,
} from "@/features/org-content-adaptation/types/adaptation";
import { formatExerciseCount } from "@/features/org-content-adaptation/utils/proposal-queue";

const EMPTY_STATE_COPY: Record<ContentAdaptationMode, { title: string; description: string }> = {
    tone_rewrite: {
        title: "Пакетов правки ещё нет",
        description:
            "Выберите этап воронки — модель предложит, как переписать его упражнения под ваш продукт и тон. Ни одна правка не попадёт в контент, пока вы её не примете.",
    },
    quality_review: {
        title: "Ревью ещё не запускали",
        description:
            "Модель прочитает упражнения этапа и скажет, что с ними не так по существу: неоднозначный ответ, очевидные дистракторы, критерии, которые нельзя проверить. Исправлять всё равно вам — ревью только показывает.",
    },
};

/**
 * O12 «Массовая правка и ревью» (docs/product/team.md §2).
 *
 * <b>The number in the heading column is `awaitingReviewCount`, not `pendingCount`.</b> A batch is
 * not done when the model finishes — it is done when a person has answered every proposal, and
 * showing the model's progress as the headline number would call a batch finished at the exact
 * moment its actual work begins.
 *
 * The whole list arrives in one read and the two tabs split it on the client: the route takes a
 * `mode` filter but does not paginate, and two requests would only buy two chances to disagree
 * about how many batches exist.
 */
export default function ContentAdaptationsPage() {
    const text = useInterfaceText();
    const workspace = useOrganizationWorkspace();
    const router = useRouter();
    const { stages } = useSkillStages();
    const jobsQuery = useContentAdaptationJobs();
    const [activeMode, setActiveMode] = useState<ContentAdaptationMode>("tone_rewrite");
    const [isStartDialogOpen, setIsStartDialogOpen] = useState(false);

    const jobs = useMemo(() => jobsQuery.data ?? [], [jobsQuery.data]);

    const awaitingCountByMode = useMemo(() => {
        const counts: Record<string, number> = {};
        for (const job of jobs) {
            if (job.awaitingReviewCount === 0) continue;
            counts[job.mode] = (counts[job.mode] ?? 0) + 1;
        }
        return counts;
    }, [jobs]);

    const visibleJobs = useMemo(
        () => jobs.filter((job) => job.mode === activeMode),
        [jobs, activeMode]
    );

    const columns: Column<ContentAdaptationJobSummary>[] = [
        {
            key: "stage",
            header: text("Этап", "Stage"),
            render: (job) => (
                <span className="font-medium text-ink">
                    {getStageMeta(job.stageKey, stages).label}
                </span>
            ),
        },
        {
            key: "mode",
            header: text("Режим", "Mode"),
            render: (job) => (
                <span className="text-ink-3">{describeAdaptationModeShort(job.mode)}</span>
            ),
        },
        {
            key: "awaiting",
            header: text("Ждут ответа", "Awaiting response"),
            align: "right",
            render: (job) => (
                <span className="tnum" style={{ fontFamily: "var(--font-mono)" }}>
                    {job.awaitingReviewCount}
                    <span className="text-ink-3"> / {job.itemCount}</span>
                </span>
            ),
        },
        {
            key: "answered",
            header: text("Принято / отклонено", "Accepted / declined"),
            align: "right",
            render: (job) => (
                <span className="tnum text-ink-3" style={{ fontFamily: "var(--font-mono)" }}>
                    {job.acceptedCount} / {job.rejectedCount}
                </span>
            ),
        },
        {
            key: "status",
            header: text("Статус", "Status"),
            render: (job) => (
                <Chip tone={jobStatusTone(job.status)} size="sm">
                    {describeJobStatus(job.status)}
                </Chip>
            ),
        },
    ];

    if (jobsQuery.isError) {
        return (
            <>
                <PageHeader
                    title={text("Массовая правка и ревью", "Batch editing and review")}
                    backHref={`${workspace}/content`}
                    backLabel={text("Контент", "Content")}
                />
                <ErrorState
                    title={text("Не удалось загрузить пакеты", "Couldn’t load batches")}
                    message={text("Проверьте подключение и попробуйте снова.", "Check your connection and try again.")}
                    onRetry={() => jobsQuery.refetch()}
                />
            </>
        );
    }

    return (
        <>
            <PageHeader
                title={text("Массовая правка и ревью", "Batch editing and review")}
                subtitle={text("Пакет — это один этап воронки. Модель предлагает, отвечаете вы: по одному упражнению за раз.", "Each batch covers one sales stage. Review the suggested changes one exercise at a time.")}
                backHref={`${workspace}/content`}
                backLabel={text("Контент", "Content")}
                action={
                    <Button variant="primary" onClick={() => setIsStartDialogOpen(true)}>{text("Переписать этап под свой продукт", "Adapt a stage to your product")}</Button>
                }
            />

            <Tabs
                className="mb-5"
                activeKey={activeMode}
                onChange={(key) => setActiveMode(key as ContentAdaptationMode)}
                items={(Object.keys(ADAPTATION_MODE_LABELS) as ContentAdaptationMode[]).map(
                    (mode) => ({
                        key: mode,
                        label: describeAdaptationMode(mode, text),
                        badge: awaitingCountByMode[mode],
                    })
                )}
            />

            <DataTable
                columns={columns}
                rows={visibleJobs}
                rowKey={(job) => job.id}
                isLoading={jobsQuery.isLoading}
                onRowClick={(job) => router.push(`${workspace}/content/adaptations/${job.id}`)}
                empty={
                    <EmptyState
                        icon="layers"
                        title={text(EMPTY_STATE_COPY[activeMode].title, activeMode === "tone_rewrite" ? "No editing batches yet" : "No reviews yet")}
                        description={text(EMPTY_STATE_COPY[activeMode].description, activeMode === "tone_rewrite" ? "Choose a stage to get suggested rewrites for your product and tone. Review each change before applying it." : "Choose a stage to review its exercises for ambiguous answers, weak distractors and unclear criteria.")}
                        action={
                            <Button variant="secondary" onClick={() => setIsStartDialogOpen(true)}>{text("Выбрать этап", "Choose a stage")}</Button>
                        }
                    />
                }
            />

            {visibleJobs.length > 0 && (
                <p className="mt-4 text-xs text-ink-3">{text("Всего в очередях этой вкладки:", "Total in these queues:")}{" "}
                    {formatExerciseCount(
                        visibleJobs.reduce((total, job) => total + job.itemCount, 0)
                    )}{text(". Кнопки «применить всё» нет: если очередь кажется длинной — этап был слишком широк.", ". Review each proposal individually.")}</p>
            )}

            {isStartDialogOpen && (
                <StartAdaptationDialog
                    open
                    mode={activeMode}
                    onClose={() => setIsStartDialogOpen(false)}
                    onStarted={(jobId) => {
                        setIsStartDialogOpen(false);
                        router.push(`${workspace}/content/adaptations/${jobId}`);
                    }}
                />
            )}
        </>
    );
}
