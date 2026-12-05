"use client";

import { useState } from "react";
import { usePlatformOrganizations } from "@/features/admin/hooks/use-organizations";
import { usePlatformTeamMembers, useSetTeamMembership, type AssignedTeamRole } from "@/features/admin/hooks/use-platform-team-members";
import { usePlatformTeamCopy } from "@/features/admin/hooks/use-platform-team-copy";
import { ErrorState } from "@/shared/components/error-state";

export function TeamMembershipEditor({ userId }: { userId: string }) {
    const t = usePlatformTeamCopy();
    const teams = usePlatformOrganizations();
    const memberships = usePlatformTeamMembers(true);
    const save = useSetTeamMembership(userId);
    const [draftTeam, setDraftTeam] = useState<string | null>(null);
    const [draftRole, setDraftRole] = useState<AssignedTeamRole | null>(null);
    if (teams.isLoadingError || memberships.isLoadingError) {
        return <ErrorState compact onRetry={() => { void teams.refetch(); void memberships.refetch(); }} />;
    }
    if (!teams.data || !memberships.data) return <p role="status">{t.loading}</p>;

    const current = memberships.data.find(member => member.userId === userId);
    const previousRole = current && current.role !== "Manager" ? "TenancyAdmin" : "Manager";
    const teamId = draftTeam ?? current?.organizationId ?? "";
    const role = draftRole ?? previousRole;
    const dirty = teamId !== (current?.organizationId ?? "") || (!!teamId && role !== previousRole);
    return (
        <fieldset disabled={save.isPending} className="mb-5 min-w-0 rounded-xl border border-line p-3">
            <legend className="px-1 text-sm font-semibold text-ink">{t.team}</legend>
            <div className="flex flex-wrap gap-3">
                <label className="grid min-w-0 gap-1 text-xs text-ink-3">{t.team}
                    <select className="min-w-0 rounded-lg border border-line bg-surface p-2 text-sm text-ink" value={teamId}
                        onChange={event => { setDraftTeam(event.target.value); save.reset(); }}>
                        <option value="">{t.personal}</option>
                        {teams.data.map(team => <option key={team.id} value={team.id} disabled={team.status === "Suspended"}>
                            {team.name}{team.status === "Suspended" ? ` (${t.suspended})` : ""}
                        </option>)}
                    </select>
                </label>
                {teamId && <label className="grid min-w-0 gap-1 text-xs text-ink-3">{t.role}
                    <select className="min-w-0 rounded-lg border border-line bg-surface p-2 text-sm text-ink" value={role}
                        onChange={event => { setDraftRole(event.target.value as AssignedTeamRole); save.reset(); }}>
                        <option value="Manager">{t.employee}</option><option value="TenancyAdmin">{t.leader}</option>
                    </select>
                </label>}
            </div>
            <button type="button" className="mt-3 rounded-lg bg-primary px-3 py-2 text-sm font-semibold text-on-primary disabled:opacity-50"
                disabled={!dirty || save.isPending} onClick={() => save.mutate(teamId ? { organizationId: teamId, role } : null,
                    { onSuccess: () => { setDraftTeam(null); setDraftRole(null); } })}>
                {save.isPending ? t.saving : t.save}
            </button>
            {save.isSuccess && <p role="status" className="mt-2 text-sm text-olive">{t.saved}</p>}
            {save.isError && <p role="alert" className="mt-2 text-sm text-bad">{t.error}</p>}
        </fieldset>
    );
}
