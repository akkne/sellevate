"use client";

import { useInterfaceText } from "@/shared/hooks/use-interface-text";
import { useOrganizationWorkspace } from "@/features/org-shell/hooks/use-organization-workspace";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useMemo, useState } from "react";
import { Icon } from "@/shared/components/icon";
import { Button } from "@/shared/components/button";
import { Chip } from "@/shared/components/chip";
import { DataTable, type Column } from "@/shared/components/data-table";
import { EmptyState } from "@/shared/components/empty-state";
import { ErrorState } from "@/shared/components/error-state";
import { WorkspacePageHeader as PageHeader } from "@/features/org-shell/components/workspace-page-header";
import {
    assignmentStatusTone,
    describeAssignmentSourceType,
    describeAssignmentStatus,
} from "@/features/org-assignments/constants/assignment-dictionary";
import type { AssignmentSummary } from "@/features/org-assignments/types/assignment";
import {
    useDeleteAssignment,
    useOrganizationAssignments,
} from "@/features/org-assignments/hooks/use-org-assignments";
import { AssignmentFunnelBar } from "@/features/org-assignments/components/assignment-funnel-bar";
import {
    describeAudienceKind,
    pluralizeContentItems,
} from "@/features/org-assignments/utils/audience-rule";
import { describeDeadline } from "@/features/org-assignments/utils/funnel";

const STATUS_FILTERS: { key: string; label: string; englishLabel: string }[] = [
    { key: "all", label: "Все", englishLabel: "All" },
    { key: "active", label: "Выдано", englishLabel: "Issued" },
    { key: "draft", label: "Черновики", englishLabel: "Drafts" },
    { key: "closed", label: "Закрыто", englishLabel: "Closed" },
];

/**
 * O2 — the list of what the РОП handed the team, with the funnel inside the row.
 *
 * The whole array is read once and filtered by chips on the client: `GET /admin/assignments` takes a
 * status but does not paginate and has no counts endpoint, so four requests would buy nothing except
 * four chances to disagree with each other about how many drafts there are.
 */
export default function OrganizationAssignmentsPage() {
    const text = useInterfaceText();
    const workspace = useOrganizationWorkspace();
    const router = useRouter();
    const assignmentsQuery = useOrganizationAssignments();
    const deleteAssignmentMutation = useDeleteAssignment();
    const [activeStatusFilter, setActiveStatusFilter] = useState("all");
    const [assignmentPendingDeletion, setAssignmentPendingDeletion] = useState<string | null>(null);

    const assignments = useMemo(() => assignmentsQuery.data ?? [], [assignmentsQuery.data]);

    const titleByAssignmentId = useMemo(() => {
        const titles = new Map<string, string>();
        for (const assignment of assignments) titles.set(assignment.id, assignment.title);
        return titles;
    }, [assignments]);

    const countByStatus = useMemo(() => {
        const counts: Record<string, number> = { all: assignments.length };
        for (const assignment of assignments) {
            counts[assignment.status] = (counts[assignment.status] ?? 0) + 1;
        }
        return counts;
    }, [assignments]);

    const visibleAssignments =
        activeStatusFilter === "all"
            ? assignments
            : assignments.filter((assignment) => assignment.status === activeStatusFilter);

    const columns: Column<AssignmentSummary>[] = [
        {
            key: "title",
            header: text("Название", "Title"),
            render: (assignment) => (
                <div className="min-w-[220px]">
                    <div className="font-bold text-ink">
                        <Link className="rounded-sm hover:underline" onClick={event => event.stopPropagation()} href={`${workspace}/assignments/${assignment.id}`}>{assignment.title}</Link>
                        {assignment.repeatWaveIndex !== null && (
                            <span className="text-ink-3"> {text("· волна", "· repeat")} {assignment.repeatWaveIndex + 1}</span>
                        )}
                    </div>
                    <div className="text-xs text-ink-3">
                        {[
                            describeAudienceKind(
                                assignment.audienceKind,
                                assignment.assignedCount || null, text
                            ),
                            `${assignment.contentItemCount} ${text(pluralizeContentItems(assignment.contentItemCount), assignment.contentItemCount === 1 ? "item" : "items")}`,
                            assignment.hasRepeatSchedule ? text("с повторами", "with repeats") : null,
                        ]
                            .filter(Boolean)
                            .join(" · ")}
                    </div>
                    {assignment.repeatOfAssignmentId !== null && (
                        <div className="text-xs text-ink-4">{text("↳ повтор", "↳ repeat")}{titleByAssignmentId.has(assignment.repeatOfAssignmentId)
                                ? ` задания «${titleByAssignmentId.get(assignment.repeatOfAssignmentId)}»`
                                : ""}
                        </div>
                    )}
                </div>
            ),
        },
        {
            key: "sourceType",
            header: text("Источник", "Source"),
            render: (assignment) => (
                <Chip tone="neutral" size="sm">
                    {describeAssignmentSourceType(assignment.sourceType, text)}
                </Chip>
            ),
        },
        {
            key: "deadline",
            header: text("Срок", "Deadline"),
            render: (assignment) => {
                const deadline = describeDeadline(assignment.deadline, undefined, text);
                const isAmber = deadline.isOverdue && assignment.status === "active";

                return (
                    <span
                        className="text-sm"
                        style={isAmber ? { color: "var(--amber)" } : undefined}
                    >
                        {deadline.text}
                    </span>
                );
            },
        },
        {
            key: "funnel",
            header: text("Воронка", "Progress funnel"),
            render: (assignment) => <AssignmentFunnelBar summary={assignment} />,
        },
        {
            key: "status",
            header: text("Статус", "Status"),
            align: "right",
            render: (assignment) => (
                <div className="flex items-center justify-end gap-2">
                    <Chip tone={assignmentStatusTone(assignment.status)} size="sm">
                        {describeAssignmentStatus(assignment.status, text)}
                    </Chip>
                    {assignment.status === "draft" && (
                        <Button
                            size="sm"
                            variant={
                                assignmentPendingDeletion === assignment.id ? "destructive" : "ghost"
                            }
                            loading={
                                deleteAssignmentMutation.isPending &&
                                assignmentPendingDeletion === assignment.id
                            }
                            onClick={(clickEvent) => {
                                clickEvent.stopPropagation();
                                if (assignmentPendingDeletion === assignment.id) {
                                    deleteAssignmentMutation.mutate(assignment.id, {
                                        onSettled: () => setAssignmentPendingDeletion(null),
                                    });
                                    return;
                                }
                                setAssignmentPendingDeletion(assignment.id);
                            }}
                        >
                            {assignmentPendingDeletion === assignment.id
                                ? text("Точно удалить?", "Confirm deletion?")
                                : text("Удалить", "Delete")}
                        </Button>
                    )}
                </div>
            ),
        },
    ];

    return (
        <>
            <PageHeader
                title={text("Задания", "Assignments")}
                subtitle={text("Короткая практика с дедлайном и порогом, выданная команде.", "Practice issued to your team, with deadlines and passing scores.")}
                action={
                    <Link href={`${workspace}/assignments/new`} className="studio-action">
                        <Icon name="plus" size={16} /> {text("Новое задание", "New assignment")}</Link>
                }
            />

            <div className="mb-5 grid grid-cols-2 gap-2 sm:grid-cols-4">
                {STATUS_FILTERS.map((filter) => (
                    <button key={filter.key} type="button" aria-pressed={activeStatusFilter === filter.key}
                        onClick={() => setActiveStatusFilter(filter.key)}
                        className="studio-status flex min-h-20 cursor-pointer flex-col items-start justify-between gap-2 rounded-xl border border-studio-rule bg-surface px-3.5 py-3 text-left text-ink hover:border-team-ink">
                        <span className="text-xs font-bold">{text(filter.label, filter.englishLabel)}</span>
                        <span className="text-3xl leading-none font-extrabold tracking-tight tabular-nums">{assignmentsQuery.data ? countByStatus[filter.key] ?? 0 : "—"}</span>
                    </button>
                ))}
            </div>

            {assignmentsQuery.isError ? (
                <ErrorState
                    title={text("Не удалось загрузить задания", "Couldn’t load assignments")}
                    message={text("Попробуйте ещё раз — данные не потеряны.", "Your assignments are saved. Try loading them again.")}
                    onRetry={() => void assignmentsQuery.refetch()}
                />
            ) : (
                <DataTable
                    columns={columns}
                    rows={visibleAssignments}
                    rowKey={(assignment) => assignment.id}
                    onRowClick={(assignment) => router.push(`${workspace}/assignments/${assignment.id}`)}
                    isLoading={assignmentsQuery.isLoading}
                    empty={
                        assignments.length === 0 ? (
                            <EmptyState
                                icon="grid"
                                title={text("Заданий пока нет", "No assignments yet")}
                                description={text("Задание — это короткая практика с дедлайном и порогом, которую вы выдаёте команде после внутреннего тренинга.", "Turn a team workshop into a short assignment with a deadline and a passing score.")}
                                action={
                                    <Link href={`${workspace}/assignments/new`} className="studio-action">{text("Создать первое задание", "Create the first assignment")}</Link>
                                }
                            />
                        ) : (
                            <EmptyState
                                icon="grid"
                                compact
                                title={text("В этом статусе ничего нет", "No assignments with this status")}
                                action={
                                    <Button
                                        variant="secondary"
                                        onClick={() => setActiveStatusFilter("all")}
                                    >{text("Показать все", "Show all")}</Button>
                                }
                            />
                        )
                    }
                />
            )}

            {deleteAssignmentMutation.isError && (
                <p className="mt-3 text-sm" style={{ color: "var(--heart)" }} role="alert">{text("Черновик не удалился. Выданное задание удалить нельзя — его можно только закрыть.", "Couldn’t delete the draft. You can close an assignment after it has been issued.")}</p>
            )}
        </>
    );
}
