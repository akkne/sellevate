import Image from "next/image";
import Link from "next/link";
import { ORGANIZATION_NAVIGATION_ITEMS } from "@/features/org-shell/constants/navigation";
import { managementHref, printColors } from "@/features/org-shell/lib/management-sections";
import { Icon } from "@/shared/components/icon";
import { useOrganizationAssignments } from "@/features/org-assignments/hooks/use-org-assignments";
import { useTeamCopy } from "../hooks/use-team-copy";
import { TeamQueryState } from "./team-section";

export function LeaderOverview() {
    const t = useTeamCopy();
    const work = useOrganizationAssignments();
    const issued = (work.data ?? []).filter(assignment => assignment.status !== "draft");
    const total = issued.reduce((count, item) => count + item.assignedCount, 0);
    const done = issued.reduce((count, item) => count + item.completedCount, 0);
    const percent = total ? Math.round(100 * done / total) : null;

    const shortcuts = [
        { path: "/org/assignments", label: t.allAssignments },
        { path: "/org", label: t.analytics },
        { path: "/org/dialogs", label: t.dialogues },
        { path: "/org/people", label: t.managePeople },
    ];
    const extraSections = ORGANIZATION_NAVIGATION_ITEMS.filter(item => !shortcuts.some(shortcut => shortcut.path === item.href));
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
                <div className="mt-4 grid gap-2 min-[450px]:grid-cols-2">
                    {shortcuts.map(({ path, label }) => {
                        const item = ORGANIZATION_NAVIGATION_ITEMS.find(entry => entry.href === path)!;
                        return <Link key={path} href={managementHref(path)}
                            className={`studio-print group relative isolate flex min-h-23 items-end overflow-hidden rounded-xl border border-studio-rule p-3.5 focus-visible:outline-team-ink! ${printColors[item.print]}`}>
                            <div className="studio-cut absolute inset-y-0 right-0 -z-10 w-[31%]">
                                <Image alt="" src={`/team/prints/${item.print}.webp`} fill sizes="100px"
                                    className="object-cover motion-safe:transition-transform motion-safe:group-hover:scale-105" />
                            </div>
                            <span className="w-[71%] text-base leading-tight font-extrabold tracking-tight text-balance">{label}</span>
                        </Link>;
                    })}
                </div>
                <details className="group mt-3">
                    <summary className="flex min-h-10 cursor-pointer list-none items-center gap-2 rounded-md text-sm font-bold text-team-ink focus-visible:outline-team-ink! [&::-webkit-details-marker]:hidden">
                        <Icon name="chevron-down" size={16} className="group-open:rotate-180" />
                        {t.locale.startsWith("en") ? "More sections" : "Ещё разделы"}
                    </summary>
                    <div className="grid gap-1 min-[450px]:grid-cols-2">
                        {extraSections.map(item => <Link key={item.href} href={managementHref(item.href)}
                            className="flex min-h-10 items-center gap-2 rounded-md px-2 text-sm font-semibold hover:bg-team-wash focus-visible:outline-team-ink!">
                            <Icon name={item.icon} size={16} />{t.locale.startsWith("en") ? item.englishLabel : item.label}
                        </Link>)}
                    </div>
                </details>
            </section>
        </div>
    );
}
