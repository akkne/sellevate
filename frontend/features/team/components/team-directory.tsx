import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { initials } from "@/features/companies/lib/avatar";
import { apiClient } from "@/shared/api/api-client";
import { Icon } from "@/shared/components/icon";
import { useTeamCopy } from "../hooks/use-team-copy";
import { TeamQueryState } from "./team-section";

interface Member { userId: string; displayName: string; isLeader: boolean }

export function TeamDirectory({ orgId, userId, isLeader }: { orgId: string; userId: string; isLeader: boolean }) {
    const t = useTeamCopy();
    const [search, setSearch] = useState("");
    const roster = useQuery({
        queryKey: ["team-directory", orgId, userId],
        queryFn: () => apiClient.get<Member[]>("/memberships/team"),
    });
    const members = roster.data ?? [];
    const canSearch = members.length >= 8;
    const term = canSearch ? search.trim().toLocaleLowerCase(t.locale) : "";
    const visible = term ? members.filter(member => member.displayName.toLocaleLowerCase(t.locale).includes(term)) : members;
    const groups = [
        { title: t.leaders, members: visible.filter(member => member.isLeader), empty: t.noLeader },
        { title: isLeader ? t.people : t.colleagues, members: visible.filter(member => !member.isLeader), empty: t.noColleagues },
    ];

    return (
        <aside id="team-directory" tabIndex={-1} aria-labelledby="team-roster-heading"
            className="min-w-0 scroll-mt-18 rounded-[20px] border border-line bg-surface focus-visible:outline-team-ink! lg:scroll-mt-5">
            <div className="flex items-center justify-between gap-3 rounded-t-[19px] bg-team-wash px-5 py-4 sm:px-6">
                <h2 id="team-roster-heading" className="team-heading">{t.directory}</h2>
                {roster.data && <span className="inline-flex min-w-8 shrink-0 items-center justify-center gap-1.5 rounded-full bg-surface px-2.5 py-1 text-xs font-bold text-team-ink tabular-nums">
                    <Icon name="team" size={14} />{members.length}
                </span>}
            </div>
            <div className="space-y-5 px-5 py-4 sm:px-6 sm:py-5">
                <TeamQueryState loading={roster.isPending} failed={roster.isError} retry={() => void roster.refetch()} />
                {canSearch && (
                    <label className="flex min-h-10 items-center gap-2 rounded-xl border border-line bg-surface-3 px-3 text-ink-secondary focus-within:outline-2 focus-within:outline-team-ink">
                        <Icon name="search" size={16} className="shrink-0" />
                        <input type="search" value={search} onChange={event => setSearch(event.target.value)} aria-label={t.searchMembers}
                            placeholder={t.searchMembers} className="min-w-0 flex-1 bg-transparent py-2 text-sm text-ink outline-none! placeholder:text-ink-3!" />
                    </label>
                )}
                {roster.data && groups.map(group => (!term || group.members.length > 0) && (
                    <section key={group.title}>
                        <h3 className="mb-1 flex items-baseline gap-2 text-xs font-bold text-team-ink">
                            <span>{group.title}</span>
                            {canSearch && <span className="font-medium text-ink-3 tabular-nums">{group.members.length}</span>}
                        </h3>
                        {group.members.length === 0 && <p className="py-2 text-sm text-ink-3">{group.empty}</p>}
                        <ul className="divide-y divide-line">
                            {group.members.map(person => (
                                <li key={person.userId} className="flex min-w-0 items-center gap-3 py-2.5">
                                    <span aria-hidden="true" className={`grid size-9 shrink-0 place-items-center rounded-full text-xs font-extrabold ${person.isLeader ? "bg-team-court text-primary" : "bg-team-wash text-team-ink"}`}>
                                        {initials(person.displayName.trim())}
                                    </span>
                                    <span className="min-w-0 flex-1 text-sm leading-tight font-bold [overflow-wrap:anywhere]">{person.displayName}</span>
                                    {person.userId === userId && <span className="shrink-0 rounded-full bg-primary-soft px-2.5 py-1 text-xs font-semibold text-primary-ink">{t.you}</span>}
                                </li>
                            ))}
                        </ul>
                    </section>
                ))}
                {term && visible.length === 0 && <p role="status" className="text-sm text-ink-secondary">{t.noMatches}</p>}
            </div>
        </aside>
    );
}
