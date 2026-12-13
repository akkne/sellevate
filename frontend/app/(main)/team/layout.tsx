"use client";

import { useEffect } from "react";
import { useRouter } from "next/navigation";
import { useHydrated } from "@/shared/hooks/use-hydrated";
import { hasTeamMembership, useAuthStore } from "@/shared/stores/auth-store";

export default function TeamLayout({ children }: { children: React.ReactNode }) {
    const { authenticatedUser, accessToken } = useAuthStore();
    const hydrated = useHydrated();
    const router = useRouter();
    const member = hasTeamMembership(authenticatedUser);
    useEffect(() => {
        if (!hydrated) return;
        if (!accessToken) router.replace("/login");
        else if (authenticatedUser && !member) router.replace("/tree");
    }, [hydrated, accessToken, authenticatedUser, member, router]);

    return hydrated && accessToken && member ? <div className="team-workspace contents">{children}</div> : null;
}
