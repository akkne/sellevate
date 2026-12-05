"use client";

import { useEffect } from "react";
import { useRouter } from "next/navigation";
import { OrganizationWorkspace } from "@/features/org-shell/hooks/use-organization-workspace";
import { useTeamCopy } from "@/features/team/hooks/use-team-copy";
import { ManagementShell } from "@/features/org-shell/components/management-shell";
import { useHydrated } from "@/shared/hooks/use-hydrated";
import { isOrganizationStaff, useAuthStore } from "@/shared/stores/auth-store";

export default function TeamManagementLayout({ children }: { children: React.ReactNode }) {
    const { authenticatedUser: user, accessToken } = useAuthStore();
    const hydrated = useHydrated();
    const router = useRouter();
    const t = useTeamCopy();
    const allowed = !!user?.orgId && isOrganizationStaff(user.orgRole);
    useEffect(() => {
        if (!hydrated) return;
        if (!accessToken) router.replace("/login");
        else if (user && !allowed) router.replace("/team");
    }, [hydrated, accessToken, user, allowed, router]);

    if (!hydrated || !accessToken || !allowed) return <p role="status" className="p-6">{t.loading}</p>;

    return (
        <OrganizationWorkspace.Provider value="/team/manage">
            <ManagementShell>{children}</ManagementShell>
        </OrganizationWorkspace.Provider>
    );
}
