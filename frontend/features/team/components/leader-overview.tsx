import { useOrganizationAssignments } from "@/features/org-assignments/hooks/use-org-assignments";
import { useTeamCopy } from "../hooks/use-team-copy";
import { TeamLink, TeamQueryState } from "./team-section";

export function LeaderOverview() {
    const t = useTeamCopy();
    const work = useOrganizationAssignments();
    const issued = (work.data ?? []).filter(assignment => assignment.status !== "draft");
    const total = issued.reduce((count, item) => count + item.assignedCount, 0);
    const done = issued.reduce((count, item) => count + item.completedCount, 0);
    const percent = total ? Math.round(100 * done / total) : null;

    return (
        <div className="min-w-0 space-y-5">
            <section className="team-panel">
                <h2 className="team-heading">{t.results}</h2>
                <TeamQueryState loading={work.isPending} failed={work.isError} retry={() => void work.refetch()} />
                {work.data && (
                    <>
                        <div className="mt-4 flex flex-wrap items-baseline gap-x-3 gap-y-1">
                            <span className="text-[clamp(3rem,5vw,4.4rem)] leading-none font-extrabold tracking-[-.07em] text-team-ink tabular-nums">
                                {percent === null ? "—" : `${percent}%`}
                            </span>
                            <span className="text-sm font-bold text-ink-2">{t.progress}</span>
                        </div>
                        {percent !== null && <progress aria-label={t.progress} value={done} max={total}
                            className="team-progress mt-3 block h-3.5 w-full -skew-x-12 [mask-image:repeating-linear-gradient(90deg,black_0_6px,transparent_6px_9px)]" />}
                        {percent === null && <p className="mt-2 text-sm text-ink-3">{t.noProgress}</p>}
                        <dl className="mt-5 grid grid-cols-3 divide-x divide-line border-t border-line pt-4">
                            {([[t.total, total], [t.done, done], [t.remaining, total - done]] as const).map(([label, count]) => (
                                <div key={label} className="flex min-w-0 flex-col-reverse justify-end gap-1 px-2.5 first:ps-0 last:pe-0 sm:px-4">
                                    <dt className="text-xs leading-snug text-ink-secondary">{label}</dt>
                                    <dd className="text-2xl leading-none font-bold tracking-tight tabular-nums">{count}</dd>
                                </div>
                            ))}
                        </dl>
                    </>
                )}
            </section>
            <section className="team-panel">
                <h2 className="team-heading">{t.manage}</h2>
                <div className="mt-3 grid gap-x-4 gap-y-1 sm:grid-cols-2">
                    <TeamLink href="/team/manage/assignments" icon="book">{t.allAssignments}</TeamLink>
                    <TeamLink href="/team/manage" icon="target">{t.analytics}</TeamLink>
                    <TeamLink href="/team/manage/dialogs" icon="message">{t.dialogues}</TeamLink>
                    <TeamLink href="/team/manage/people" icon="users">{t.managePeople}</TeamLink>
                </div>
            </section>
        </div>
    );
}
