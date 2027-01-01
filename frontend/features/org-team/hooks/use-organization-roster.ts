"use client";

import { useQuery } from "@tanstack/react-query";
import { apiClient } from "@/shared/api/api-client";
import type { OrganizationMembership } from "@/features/org-team/types/organization-membership";

const ROSTER_STALE_TIME_MILLISECONDS = 300_000;

/** The full roster also identifies former members. Keep the skill map usable if this read fails. */
export function useOrganizationRoster() {
    return useQuery<OrganizationMembership[]>({
        queryKey: ["org", "team", "roster"],
        queryFn: () => apiClient.get<OrganizationMembership[]>("/memberships?status=all"),
        staleTime: ROSTER_STALE_TIME_MILLISECONDS,
        retry: false,
    });
}
