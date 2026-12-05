import { setAdminLanguage } from "@/features/admin/lib/admin-language-preference";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, expect, it, vi } from "vitest";
import AdminUsersPage from "@/app/(admin)/admin/users/page";
import { useAuthStore } from "@/shared/stores/auth-store";

afterEach(() => {
    cleanup();
    useAuthStore.setState({ authenticatedUser: null });
    vi.restoreAllMocks();
});

it.each([
    { locale: "ru" as const, manage: "Управлять", dialog: "Настройки пользователя", name: "Имя", close: "Закрыть" },
    { locale: "en" as const, manage: "Manage", dialog: "User settings", name: "Display name", close: "Close" },
])("opens user settings on the themed panel from the $locale users list", async labels => {
    setAdminLanguage(labels.locale);
    useAuthStore.getState().setAuthenticatedUser({
        id: "staff", email: "staff@example.test", displayName: "Staff", role: "SuperAdmin",
        isOnboardingCompleted: true, orgId: null, orgRole: null,
    });
    const person = {
        id: "learner", email: "learner@example.test", displayName: "Alex", role: "User",
        isEmailVerified: true, authProvider: "Password", createdAt: "2026-01-01",
    };
    const client = new QueryClient({ defaultOptions: { queries: { staleTime: Infinity } } });
    client.setQueryData(["admin", "users"], [person]);
    client.setQueryData(["admin", "users", "detail", person.id], person);
    client.setQueryData(["admin", "organizations"], []);
    client.setQueryData(["admin", "team-memberships"], []);
    render(<QueryClientProvider client={client}><AdminUsersPage /></QueryClientProvider>);

    const user = userEvent.setup();
    await user.click(screen.getByRole("button", { name: labels.manage }));
    const panel = screen.getByRole("dialog", { name: labels.dialog });
    expect(panel).toHaveClass("bg-surface");
    expect(within(panel).getByRole("textbox", { name: labels.name })).toHaveValue(person.displayName);
    await user.click(within(panel).getByRole("button", { name: labels.close }));
    expect(panel).not.toBeInTheDocument();
});
