"use client";

import Link from "next/link";
import { useHydrated } from "@/shared/hooks/use-hydrated";
import { isOrganizationStaff, useAuthStore } from "@/shared/stores/auth-store";
import { Icon } from "@/shared/components/icon";
import { useTeamCopy } from "@/features/team/hooks/use-team-copy";
import { TeamDirectory } from "@/features/team/components/team-directory";
import { LeaderOverview } from "@/features/team/components/leader-overview";
import { EmployeeProgress } from "@/features/team/components/employee-progress";
import { EmployeeWork } from "@/features/team/components/employee-work";

export function TeamDashboard({ homework = false }: { homework?: boolean }) {
    const { accessToken, authenticatedUser: user } = useAuthStore();
    const hydrated = useHydrated();
    const t = useTeamCopy();
    const isLeader = isOrganizationStaff(user?.orgRole);

    return (
        <div className="mx-auto max-w-6xl px-4 py-6 text-ink sm:px-8 sm:py-10 lg:px-12">
            <header className="mb-7 border-b border-line pb-6">
                {user?.orgName && <p className="mb-2 flex items-center gap-2 text-sm font-semibold text-ink-3"><Icon name="building" size={16} className="shrink-0" />{user.orgName}</p>}
                <h1 className="flex items-center gap-3 text-4xl font-bold tracking-tight sm:text-5xl">
                    <Icon name="briefcase" size="2xl" className="shrink-0" />
                    {t.myTeam}
                </h1>
                {user?.orgId && !isLeader && (
                    <nav aria-label={t.myTeam} className="mt-5 flex gap-2">
                        {([[t.overview, "/team", !homework], [t.homeworkTab, "/team/homework", homework]] as const).map(([label, href, current]) => (
                            <Link key={href} href={href} aria-current={current ? "page" : undefined}
                                className={`rounded-xl border px-4 py-2 font-semibold ${href === "/team/homework" ? "border-ink-3" : "border-transparent"} ${current ? "bg-ink text-surface" : "text-ink-2 hover:bg-surface-3"}`}>
                                {label}
                            </Link>
                        ))}
                    </nav>
                )}
            </header>
            {!hydrated || (accessToken && !user) ? <p role="status">{t.loading}</p>
                : !accessToken ? <Link className="underline" href="/login">{t.login}</Link>
                : !user?.orgId ? <p>{t.noOrg}</p>
                : <div className="grid items-start gap-6 lg:grid-cols-[minmax(0,3fr)_minmax(19rem,2fr)] lg:gap-8">
                    {isLeader ? <LeaderOverview /> : homework ? <EmployeeWork /> : <EmployeeProgress />}
                    <TeamDirectory key={user.id} orgId={user.orgId} userId={user.id} isLeader={isLeader} />
                </div>}
        </div>
    );
}
