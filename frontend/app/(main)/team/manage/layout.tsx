"use client";

import Link from "next/link";
import { Suspense, useEffect } from "react";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { OrganizationWorkspace } from "@/features/org-shell/hooks/use-organization-workspace";
import { useTeamCopy } from "@/features/team/hooks/use-team-copy";
import { readTeamWindow, teamResultsHref } from "@/features/org-team/constants/team-window";
import { Icon } from "@/shared/components/icon";
import { useHydrated } from "@/shared/hooks/use-hydrated";
import { isOrganizationStaff, useAuthStore } from "@/shared/stores/auth-store";

function ManagementBackLink() {
    const pathname = usePathname();
    const search = useSearchParams();
    const returnsToResults = pathname === "/team/manage/assignments" && search.get("from") === "results";
    const href = returnsToResults ? teamResultsHref("/team/manage", readTeamWindow(search.get("days"))) : "/team";
    return (
        <Link
            href={href}
            className="inline-flex min-h-11 items-center gap-2 rounded-xl border border-line bg-surface px-4 text-sm font-semibold text-ink hover:border-line-strong hover:bg-bg-2 focus-visible:outline-2 focus-visible:outline-primary"
        >
            <Icon name="arrow-left" size={16} />
            {returnsToResults ? "Назад к результатам команды" : "Назад к моей команде"}
        </Link>
    );
}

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
            <div className="mx-auto max-w-7xl px-4 py-6 sm:px-8 lg:px-12">
                <div className="mb-5 min-h-11">
                    <Suspense>
                        <ManagementBackLink />
                    </Suspense>
                </div>
                {children}
            </div>
        </OrganizationWorkspace.Provider>
    );
}
