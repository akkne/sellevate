"use client";

import { useHydrated } from "@/shared/hooks/use-hydrated";

import { Button } from "@/shared/components/button";
import { EmptyState } from "@/shared/components/empty-state";
import { useLogout } from "@/features/auth/hooks/use-auth";
import { isPlatformStaff, useAuthStore } from "@/shared/stores/auth-store";

/**
 * Placeholder until a real one is configured — nothing in the repo declares a support address, and
 * the domain is the one `infra/README.md` routes.
 */
const SUPPORT_EMAIL = "support@sellevate.site";


/** Older access tokens may need a refresh before tenant-scoped course queries can run. */
export function AwaitingOrganizationGate({ children }: { children: React.ReactNode }) {
    const { authenticatedUser, accessToken } = useAuthStore();
    const logoutMutation = useLogout();

    const isMounted = useHydrated();

    if (!isMounted) return null;
    if (accessToken && !authenticatedUser) {
        const english = navigator.language.toLowerCase().startsWith("en");
        return <p role="status" className="p-6 text-ink-2">{english ? "Opening your workspace…" : "Открываем учебное пространство…"}</p>;
    }

    const isWaitingForAnInvitation =
        !!authenticatedUser &&
        !authenticatedUser.orgId &&
        !isPlatformStaff(authenticatedUser.role);

    if (!isWaitingForAnInvitation) return <>{children}</>;

    return (
        <div className="mx-auto max-w-xl py-10">
            <EmptyState
                icon="clock"
                title="Ждём приглашение от компании"
                description={
                    "Аккаунт создан, но он пока не привязан ни к одной организации, поэтому " +
                    "тренажёр ещё не доступен. Доступ открывает администратор вашей компании — " +
                    "попросите его отправить приглашение на этот адрес. Если вы сами администратор " +
                    "и это ошибка, напишите нам."
                }
                action={
                    <div className="flex flex-wrap items-center justify-center gap-2">
                        <a href={`mailto:${SUPPORT_EMAIL}`}>
                            <Button variant="primary">Написать в поддержку</Button>
                        </a>
                        {/* The exit has to live here: the gate covers /settings too, and without it
                            a person waiting for an invitation could not even sign out. */}
                        <Button
                            variant="ghost"
                            onClick={() => logoutMutation.mutate()}
                            loading={logoutMutation.isPending}
                        >
                            Выйти
                        </Button>
                    </div>
                }
            />
        </div>
    );
}
