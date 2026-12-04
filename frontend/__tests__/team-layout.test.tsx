import { render, screen } from "@testing-library/react";
import { beforeEach, expect, it, vi } from "vitest";
import TeamLayout from "@/app/(main)/team/layout";
import { useAuthStore } from "@/shared/stores/auth-store";

const router = vi.hoisted(() => ({ replace: vi.fn() }));
vi.mock("next/navigation", () => ({ useRouter: () => router }));
const personal = { id: "user", displayName: "User", email: "", role: "User" as const, orgId: "user", isOnboardingCompleted: true };
beforeEach(() => router.replace.mockClear());
it("redirects direct team links for a personal learner before mounting team content", () => {
    useAuthStore.setState({ accessToken: "test", authenticatedUser: personal });
    render(<TeamLayout><p>Roster</p></TeamLayout>);
    expect(router.replace).toHaveBeenCalledWith("/tree");
    expect(screen.queryByText("Roster")).toBeNull();
});
it("opens the team area for an assigned employee", () => {
    useAuthStore.setState({ accessToken: "test", authenticatedUser: { ...personal, orgId: "org", orgRole: "Manager" } });
    render(<TeamLayout><p>Roster</p></TeamLayout>);
    expect(screen.getByText("Roster")).toBeTruthy();
    expect(router.replace).not.toHaveBeenCalled();
});
