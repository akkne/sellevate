import Link from "next/link";
import { Icon } from "@/shared/components/icon";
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
        <div className="min-w-0 space-y-7">
            <section>
                <h2 className="mb-4 text-2xl font-bold tracking-tight">{t.results}</h2>
                <div className="rounded-2xl bg-primary-soft p-5 text-primary-ink sm:p-6">
                    <h3 className="flex items-center gap-2 font-semibold"><Icon name="target" size={18} />{t.progress}</h3>
                    <TeamQueryState loading={work.isPending} failed={work.isError} retry={() => void work.refetch()} />
                    {work.data && (percent === null ? <p className="mt-4">{t.noProgress}</p> : <>
                        <p className="my-3 text-5xl font-bold tracking-tight tabular-nums">{percent}%</p>
                        <progress aria-label={t.progress} value={done} max={total} className="team-progress block h-2 w-full overflow-hidden rounded-full" />
                        <dl className="mt-5 grid grid-cols-3 gap-3 text-sm">
                            {[[t.total, total], [t.done, done], [t.remaining, total - done]].map(([label, count]) => (
                                <div key={label}><dt>{label}</dt><dd className="mt-1 text-2xl font-bold tabular-nums">{count}</dd></div>
                            ))}
                        </dl>
                    </>)}
                </div>
            </section>
            <section>
                <div className="mb-3 flex flex-wrap items-center justify-between gap-3">
                    <h2 className="text-xl font-bold tracking-tight">{t.manage}</h2>
                    <Link href="/team/manage/assignments/new" className="inline-flex min-h-10 items-center gap-2 rounded-xl bg-primary px-4 font-semibold text-on-primary hover:brightness-95">
                        <Icon name="plus" size={16} />{t.assign}
                    </Link>
                </div>
                <div className="divide-y divide-line">
                    <TeamLink href="/team/manage/assignments" icon="book">{t.allAssignments}</TeamLink>
                    <TeamLink href="/team/manage" icon="target">{t.analytics}</TeamLink>
                    <TeamLink href="/team/manage/dialogs" icon="message">{t.dialogues}</TeamLink>
                    <TeamLink href="/team/manage/people" icon="users">{t.managePeople}</TeamLink>
                </div>
            </section>
        </div>
    );
}
