"use client";

import { useTeamCopy } from "@/features/team/hooks/use-team-copy";
import { hasTeamMembership, useAuthStore } from "@/shared/stores/auth-store";
import type { IconName } from "@/shared/components/icon";

interface NavigationItem {
    href: string;
    icon: IconName;
    label: string;
}

const path: NavigationItem = { href: "/tree", icon: "compass", label: "Путь" };
const practice: NavigationItem = { href: "/dialog", icon: "message", label: "Практика" };
const friends: NavigationItem = { href: "/friends", icon: "users", label: "Друзья" };
const guidebook: NavigationItem = { href: "/guidebook", icon: "book", label: "Справочник" };
const profile: NavigationItem = { href: "/profile", icon: "user", label: "Профиль" };
const settings: NavigationItem = { href: "/settings", icon: "settings", label: "Настройки" };

// The discussion forum remains accessible by URL only.
export function useMainNavigation() {
    const hasTeam = useAuthStore(state => hasTeamMembership(state.authenticatedUser));
    const t = useTeamCopy();
    const team: NavigationItem = { href: "/team", icon: "briefcase", label: t.myTeam };
    const companies: NavigationItem = { href: "/companies", icon: "building", label: t.companies };
    const primary = [path, practice, hasTeam ? team : companies];
    const secondary = hasTeam ? [companies] : [];

    return {
        rail: [...primary, guidebook, friends, ...secondary],
        bottom: [...primary, friends, profile],
        top: [...secondary, guidebook, settings],
    };
}
