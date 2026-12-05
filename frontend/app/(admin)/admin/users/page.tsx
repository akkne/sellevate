"use client";

import { adminRoleName, adminSignInMethod } from "@/features/admin/lib/admin-account-labels";
import { useAdminText } from "@/features/admin/hooks/use-admin-text";
import Link from "next/link";
import { useMemo, useState } from "react";
import { useAdminUsers } from "@/features/admin/hooks/use-admin";
import { usePlatformOrganizations } from "@/features/admin/hooks/use-organizations";
import { usePlatformTeamMembers } from "@/features/admin/hooks/use-platform-team-members";
import { usePlatformTeamCopy } from "@/features/admin/hooks/use-platform-team-copy";
import { UserDetailModal } from "@/features/admin/components/user-detail-modal";
import { UserAvatar } from "@/shared/components/user-avatar";
import { canManagePlatformUsers, isPlatformStaff, useAuthStore } from "@/shared/stores/auth-store";
import { AdminErrorState } from "@/features/admin/components/admin-error-state";

const roleBadgeClass: Record<string, string> = {
    User: "bg-bg-2 text-ink-3", Admin: "bg-indigo-soft text-indigo-ink", SuperAdmin: "bg-olive-soft text-olive",
};

export default function AdminUsersPage() {
    const tr = useAdminText();
    const { authenticatedUser } = useAuthStore();
    const t = usePlatformTeamCopy();
    const canManage = canManagePlatformUsers(authenticatedUser?.role);
    const users = useAdminUsers();
    const teams = usePlatformOrganizations(canManage);
    const memberships = usePlatformTeamMembers(canManage);
    const [selectedId, setSelectedId] = useState<string | null>(null);
    const [search, setSearch] = useState("");
    const [teamFilter, setTeamFilter] = useState("all");
    const teamsById = useMemo(() => new Map(teams.data?.map(team => [team.id, team.name])), [teams.data]);
    const teamsByUser = useMemo(() => {
        const byUser = new Map<string, string[]>();
        for (const member of memberships.data ?? []) {
            const ids = byUser.get(member.userId) ?? [];
            ids.push(member.organizationId);
            byUser.set(member.userId, ids);
        }
        return byUser;
    }, [memberships.data]);
    if (!isPlatformStaff(authenticatedUser?.role)) return <p>{t.staff}</p>;

    const query = search.trim().toLowerCase();
    const filtered = (users.data ?? []).filter(user => {
        const ids = teamsByUser.get(user.id) ?? [];
        return (teamFilter === "all" || (teamFilter === "personal" ? ids.length === 0 : ids.includes(teamFilter)))
            && (!query || user.email.toLowerCase().includes(query) || user.displayName.toLowerCase().includes(query));
    });
    const error = users.isLoadingError || (canManage && (teams.isLoadingError || memberships.isLoadingError));
    const loading = users.isLoading || (canManage && (teams.isLoading || memberships.isLoading));
    return (
        <div>
            <div className="mb-5 flex flex-wrap items-baseline justify-between gap-3">
                <h1 className="text-xl font-bold text-ink">{t.users}</h1>
                {canManage && <Link className="font-semibold text-indigo-ink hover:underline" href="/admin/organizations">{t.createTeam}</Link>}
            </div>
            <div className="mb-4 flex flex-wrap gap-3">
                <label className="grid gap-1 text-xs text-ink-3">{t.find}
                    <input type="search" value={search} onChange={event => setSearch(event.target.value)}
                        className="min-w-60 rounded-lg border border-line bg-surface px-3 py-2 text-sm text-ink" />
                </label>
                {canManage && <label className="grid gap-1 text-xs text-ink-3">{t.chooseTeam}
                    <select className="rounded-lg border border-line bg-surface px-3 py-2 text-sm text-ink" value={teamFilter}
                        onChange={event => setTeamFilter(event.target.value)}>
                        <option value="all">{t.allTeams}</option><option value="personal">{t.personal}</option>
                        {teams.data?.map(team => <option key={team.id} value={team.id}>{team.name}</option>)}
                    </select>
                </label>}
            </div>
            {error ? <AdminErrorState onRetry={() => { void users.refetch(); if (canManage) { void teams.refetch(); void memberships.refetch(); } }} />
                : loading ? <p role="status">{t.loading}</p>
                : !filtered.length ? <p className="text-sm text-ink-3">{t.noResults}</p>
                : <div className="overflow-x-auto">
                    <table className="w-full min-w-[640px] border-collapse text-left text-sm">
                        <thead className="border-b border-line text-xs text-ink-3">
                            <tr>{[tr("Email"), t.displayName, ...(canManage ? [t.team] : []), t.provider, t.platformRole, t.registered, ""].map(label =>
                                <th key={label} scope="col" className="px-3 py-2 font-medium">{label}</th>)}</tr>
                        </thead>
                        <tbody>{filtered.map(user => (
                            <tr key={user.id} className="cursor-pointer border-b border-line hover:bg-bg-2" onClick={() => setSelectedId(user.id)}>
                                <td className="px-3 py-2 text-ink"><div className="flex items-center gap-2">
                                    <UserAvatar avatarUrl={user.avatarUrl} seed={user.displayName} size={28} circle />
                                    <span>{user.email}{!user.isEmailVerified && <small className="text-ink-3"> ({t.unverified})</small>}</span>
                                </div></td>
                                <td className="px-3 py-2">{user.displayName}{authenticatedUser?.id === user.id && ` (${t.you})`}</td>
                                {canManage && <td className="px-3 py-2">{teamsByUser.get(user.id)?.map(id => teamsById.get(id) ?? id).join(", ") || t.personal}</td>}
                                <td className="px-3 py-2 text-ink-3">{adminSignInMethod(user.authProvider, tr)}</td>
                                <td className="px-3 py-2"><span className={`rounded-full px-2 py-1 text-xs ${roleBadgeClass[user.role] ?? ""}`}>{adminRoleName(user.role, tr)}</span></td>
                                <td className="px-3 py-2 text-ink-3">{new Date(user.createdAt).toLocaleDateString(tr.locale)}</td>
                                <td className="px-3 py-2 text-right"><button type="button" className="text-indigo-ink hover:underline"
                                    onClick={() => setSelectedId(user.id)}>{canManage ? t.manage : t.view}</button></td>
                            </tr>
                        ))}</tbody>
                    </table>
                </div>}
            {selectedId && <UserDetailModal key={selectedId} userId={selectedId} isSelf={selectedId === authenticatedUser?.id}
                canManageUser={canManage} onClose={() => setSelectedId(null)} />}
        </div>
    );
}
