"use client";

import Image from "next/image";
import Link from "next/link";
import { QueryLink } from "@/shared/components/query-link";
import { useHydrated } from "@/shared/hooks/use-hydrated";
import { isOrganizationStaff, useAuthStore } from "@/shared/stores/auth-store";
import { Icon } from "@/shared/components/icon";
import { useTeamCopy } from "../hooks/use-team-copy";
import { TeamDirectory } from "./team-directory";
import { LeaderOverview } from "./leader-overview";
import { EmployeeProgress } from "./employee-progress";
import { EmployeeWork } from "./employee-work";

export function TeamDashboard({ homework = false }: { homework?: boolean }) {
    const { accessToken, authenticatedUser: user } = useAuthStore();
    const hydrated = useHydrated();
    const t = useTeamCopy();
    const isLeader = isOrganizationStaff(user?.orgRole);

    return (
        <div lang={t.locale} className="mx-auto max-w-[76rem] px-3.5 py-4 text-ink sm:px-6 sm:py-6 xl:px-9">
            <header className="relative isolate overflow-hidden rounded-[22px] bg-team-court text-white sm:rounded-[28px]">
                <Image src="/team/courtside.webp" alt="" fill preload
                    sizes="(max-width: 767px) 760px, (max-width: 1023px) 900px, (max-width: 1450px) calc(100vw - 130px), 1260px"
                    className="-z-20 object-cover object-[55%_50%] sm:object-center" />
                <div aria-hidden="true" className="pointer-events-none absolute inset-0 -z-10 bg-linear-to-r from-team-court/90 via-team-court/45 to-transparent sm:via-transparent" />
                <div className="flex min-h-[218px] flex-col items-start justify-between gap-5 p-5 sm:min-h-[252px] sm:px-8 sm:py-6 lg:min-h-[274px] lg:px-10 lg:py-7">
                    <div className="flex w-full items-center justify-between gap-3">
                        <p className="flex min-w-0 max-w-[72%] items-center gap-2 rounded-lg bg-team-court/90 pe-2.5 text-sm font-bold sm:max-w-[46%] sm:bg-transparent sm:pe-0">
                            <span className="grid size-7 shrink-0 place-items-center rounded-lg bg-primary text-on-primary">
                                <Icon name="briefcase" size={16} />
                            </span>
                            <span className="truncate" title={user?.orgName ?? undefined}>{user?.orgName || (isLeader ? t.leader : t.employee)}</span>
                        </p>
                        {user?.orgId && <a href="#team-directory" aria-label={t.directory} title={t.directory}
                            className="team-cover-control grid size-10 shrink-0 place-items-center rounded-full bg-team-court/85 text-white lg:hidden">
                            <Icon name="team" size={19} />
                        </a>}
                    </div>
                    <h1 className="w-min text-[clamp(3rem,6.3vw,5.45rem)] leading-[.9] font-extrabold tracking-[-.052em]">{t.myTeam}</h1>
                    {isLeader ? (
                        <Link className="team-cover-control inline-flex min-h-10 items-center gap-2 rounded-full bg-primary ps-3.5 pe-4 text-sm font-bold text-on-primary hover:bg-primary-strong" href="/team/manage/assignments/new">
                            <Icon name="plus" size={17} />{t.assign}
                        </Link>
                    ) : user?.orgRole && (
                        <nav aria-label={t.myTeam} className="inline-flex max-w-full flex-wrap gap-1 rounded-[24px] bg-team-court/90 p-1">
                            {([[t.overview, "/team", "grid", !homework], [t.homeworkTab, "/team/homework", "book", homework]] as const).map(([label, href, icon, current]) => (
                                <QueryLink key={href} href={href} aria-current={current ? "page" : undefined}
                                    className={`team-cover-control inline-flex min-h-10 items-center gap-2 rounded-full border px-3 text-sm font-bold ${current ? "border-primary bg-primary text-on-primary" : "border-white/45 text-white hover:bg-white/15"}`}>
                                    <Icon name={icon} size={15} className="max-[359px]:hidden" />{label}
                                </QueryLink>
                            ))}
                        </nav>
                    )}
                </div>
            </header>
            {!hydrated || (accessToken && !user) ? <p className="py-6" role="status">{t.loading}</p>
                : !accessToken ? <Link className="inline-block py-6 underline" href="/login">{t.login}</Link>
                : !user?.orgId ? <p className="py-6">{t.noOrg}</p>
                : <div className="mt-5 grid items-start gap-5 lg:grid-cols-[minmax(0,1.8fr)_minmax(16rem,1fr)] xl:gap-6">
                    {homework ? <EmployeeWork /> : isLeader ? <LeaderOverview /> : <EmployeeProgress />}
                    <TeamDirectory key={user.id} orgId={user.orgId} userId={user.id} isLeader={isLeader} />
                </div>}
        </div>
    );
}
