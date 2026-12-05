"use client";

import { useTeamCopy } from "@/features/team/hooks/use-team-copy";
import { hasTeamMembership, useAuthStore } from "@/shared/stores/auth-store";
import type { IconName } from "@/shared/components/icon";

interface NavigationItem {
    href: string;
    icon: IconName;
    label: string;
    shortLabel?: string;
}

const practice: NavigationItem = { href: "/dialog", icon: "message", label: "Практика" };
const profile: NavigationItem = { href: "/profile", icon: "user", label: "Профиль" };
const settings: NavigationItem = { href: "/settings", icon: "settings", label: "Настройки" };

// The discussion forum remains accessible by URL only.
export function useMainNavigation() {
    const hasTeam = useAuthStore(state => hasTeamMembership(state.authenticatedUser));
    const t = useTeamCopy();
    const path: NavigationItem = { href: "/tree", icon: "compass", label: t.course, shortLabel: t.training };
    const team: NavigationItem = { href: "/team", icon: "briefcase", label: t.myTeam };
    const companies: NavigationItem = { href: "/companies", icon: "building", label: t.companies };
    const guidebook: NavigationItem = { href: "/guidebook", icon: "book", label: t.guidebook };
    const primary = [path, practice, hasTeam ? team : companies];
    const secondary = hasTeam ? [companies] : [];
    const rail: NavigationItem[] = [...primary, { ...guidebook, icon: "lightbulb" }, ...secondary];

    return {
        rail,
        bottom: [...primary, profile],
        top: [...secondary, guidebook, settings],
    };
}
