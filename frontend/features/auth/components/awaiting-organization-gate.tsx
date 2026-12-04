"use client";

import { useHydrated } from "@/shared/hooks/use-hydrated";
import { useAuthStore } from "@/shared/stores/auth-store";

export function AwaitingOrganizationGate({ children }: { children: React.ReactNode }) {
    const { authenticatedUser, accessToken } = useAuthStore();
    if (!useHydrated()) return null;
    if (accessToken && !authenticatedUser) {
        const english = navigator.language.toLowerCase().startsWith("en");
        return <p role="status" className="p-6 text-ink-2">{english ? "Opening your workspace…" : "Открываем учебное пространство…"}</p>;
    }
    return <>{children}</>;
}
