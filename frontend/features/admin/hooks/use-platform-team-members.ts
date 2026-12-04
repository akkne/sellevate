import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { apiClient } from "@/shared/api/api-client";
import type { OrgRole } from "@/shared/stores/auth-store";

export type AssignedTeamRole = "Manager" | "TenancyAdmin";
export interface TeamMembership { userId: string; organizationId: string; role: OrgRole }
const membershipKey = ["admin", "team-memberships"] as const;

export function usePlatformTeamMembers(enabled: boolean) {
    return useQuery({
        queryKey: membershipKey,
        queryFn: () => apiClient.get<TeamMembership[]>("/admin/platform/team-memberships"),
        enabled,
    });
}

export function useSetTeamMembership(userId: string) {
    const client = useQueryClient();
    const path = `/admin/platform/users/${userId}/team`;
    return useMutation({
        mutationFn: (team: { organizationId: string; role: AssignedTeamRole } | null) =>
            team ? apiClient.put<void>(path, team) : apiClient.delete<void>(path),
        onSuccess: () => client.invalidateQueries({ queryKey: membershipKey }),
    });
}
