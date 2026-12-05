import { QueryLink } from "@/shared/components/query-link";
import { useSearchParams } from "next/navigation";
import { Icon } from "@/shared/components/icon";
import { describeCompletionRule, useActiveAssignments, useMyAssignmentSummary, type ActiveAssignment } from "@/features/assignments/hooks/use-assignments";
import { assignmentItemHref } from "@/features/assignments/utils/item-link";
import { useTeamCopy } from "../hooks/use-team-copy";
import { TeamLink, TeamQueryState } from "./team-section";

function HomeworkCard({ assignment, updatedAt }: { assignment: ActiveAssignment; updatedAt: number }) {
    const t = useTeamCopy();
    const retry = assignment.status === "failed_threshold";
    const status = retry ? t.threshold : assignment.status === "in_progress" ? t.started : t.assigned;
    const due = assignment.deadline && new Date(assignment.deadline);
    const late = due && due.getTime() < updatedAt;
    const rule = describeCompletionRule(assignment.completionRule, t.locale);

    return (
        <article className="team-panel">
            <div className="flex flex-wrap items-center justify-between gap-2 text-xs font-semibold">
                <span className={`inline-flex items-center gap-1.5 rounded-full px-2.5 py-1 ${retry ? "bg-warn-soft text-ink" : "bg-team-wash text-team-ink"}`}>
                    <Icon name={retry ? "target" : "book"} size={14} />{status}
                </span>
                <span className="inline-flex items-center gap-1.5 text-ink-secondary">
                    <Icon name={late ? "warning" : "clock"} size={14} />
                    {due ? `${late ? t.late : t.due} · ${due.toLocaleDateString(t.locale, { month: "short", day: "numeric" })}` : t.noDeadline}
                </span>
            </div>
            <h3 className="mt-4 text-2xl leading-tight font-extrabold tracking-[-.04em] [overflow-wrap:anywhere]">{assignment.title}</h3>
            {assignment.goal && <p className="mt-2 text-sm leading-relaxed text-ink-secondary [overflow-wrap:anywhere]">{assignment.goal}</p>}
            {rule && <p className="mt-3 flex items-start gap-2 text-sm text-ink-2">
                <Icon name="target" size={16} className="mt-0.5 shrink-0 text-team-ink" />{rule}
            </p>}
            {assignment.content.length > 0 && <ul className="mt-4 divide-y divide-line border-t border-line pt-1">
                {assignment.content.map(item => {
                    const href = assignmentItemHref(item);
                    const label = item.title || t.content[item.kind];
                    return <li key={`${item.kind}-${item.reference}`}>{href
                        ? <TeamLink href={href} icon="arrow-right">{label}</TeamLink>
                        : <span className="block py-3 text-sm text-ink-3 [overflow-wrap:anywhere]">{label}</span>}</li>;
                })}
            </ul>}
            {assignment.attemptCount > 0 && <p className="mt-3 border-t border-line pt-3 text-xs text-ink-secondary">
                {t.attempts} · {assignment.attemptCount}{assignment.bestScore !== null && ` · ${t.best} ${assignment.bestScore}`}
            </p>}
        </article>
    );
}

function HomeworkSummary({ assignmentId }: { assignmentId: string }) {
    const t = useTeamCopy();
    const summary = useMyAssignmentSummary(assignmentId);
    if (summary.isPending || summary.isLoadingError) {
        return <TeamQueryState loading={summary.isPending} failed={summary.isLoadingError} retry={() => void summary.refetch()} />;
    }
    if (!summary.data) return <p role="status">{t.assignmentUnavailable}</p>;

    const { title, goal, assignmentStatus, progressStatus, opensAt, bestScore, attemptCount } = summary.data;
    let status = t.assigned;
    if (progressStatus === "completed") status = t.completedHomework;
    else if (assignmentStatus === "closed") status = t.closedHomework;
    else if (opensAt && Date.parse(opensAt) > summary.dataUpdatedAt) status = `${t.availableFrom} · ${new Date(opensAt).toLocaleString(t.locale)}`;
    return (
        <article className="team-panel">
            <p className="text-sm font-semibold text-team-ink">{status}</p>
            <h3 className="mt-4 text-2xl font-extrabold tracking-tight [overflow-wrap:anywhere]">{title}</h3>
            {goal && <p className="mt-2 text-sm text-ink-secondary [overflow-wrap:anywhere]">{goal}</p>}
            {attemptCount > 0 && <p className="mt-3 border-t border-line pt-3 text-xs text-ink-secondary">
                {t.attempts} · {attemptCount}{bestScore !== null && ` · ${t.best} ${bestScore}`}
            </p>}
        </article>
    );
}

export function EmployeeWork() {
    const t = useTeamCopy();
    const work = useActiveAssignments();
    const requestedId = useSearchParams().get("assignment");
    const active = work.isFetchedAfterMount ? work.data : undefined;
    const assignments = requestedId ? active?.filter(item => item.id === requestedId) : active;
    return (
        <section className="min-w-0">
            <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
                <h2 className="team-heading">{t.homework}</h2>
                {requestedId && <QueryLink href="/team/homework" className="font-semibold text-team-ink underline">{t.allAssignments}</QueryLink>}
            </div>
            <TeamQueryState loading={work.isPending || (!work.isFetchedAfterMount && work.isFetching)} failed={work.isError} retry={() => void work.refetch()} />
            {requestedId && assignments?.length === 0 && <HomeworkSummary assignmentId={requestedId} />}
            {!requestedId && assignments?.length === 0 && (
                <div className="rounded-[20px] bg-team-wash p-5 sm:p-6">
                    <span className="grid size-11 place-items-center rounded-full bg-team-court text-primary"><Icon name="check" size={23} /></span>
                    <h3 className="mt-4 text-xl font-extrabold tracking-tight text-ink">{t.noHomework}</h3>
                    <p className="mt-1 text-sm text-ink-secondary">{t.noHomeworkHint}</p>
                    <div className="mt-4 border-t border-team-track pt-2"><TeamLink href="/tree" icon="compass">{t.course}</TeamLink></div>
                </div>
            )}
            <div className="space-y-4">
                {assignments?.map(assignment => <HomeworkCard key={assignment.id} assignment={assignment} updatedAt={work.dataUpdatedAt} />)}
            </div>
        </section>
    );
}
