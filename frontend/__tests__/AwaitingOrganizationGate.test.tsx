import { describe, it, expect, vi, beforeEach } from "vitest";
import { act, render, screen } from "@testing-library/react";

vi.mock("next/navigation", () => ({
    useRouter: () => ({ push: vi.fn() }),
}));

import { AwaitingOrganizationGate } from "@/features/auth/components/awaiting-organization-gate";
import { useAuthStore, type UserRole } from "@/shared/stores/auth-store";

function signIn(role: UserRole, orgId: string | null) {
    useAuthStore.getState().setAuthenticatedUser({
        id: "u1",
        email: "someone@test.com",
        displayName: "Someone",
        isOnboardingCompleted: true,
        role,
        orgId,
        orgRole: orgId ? "Manager" : null,
    });
}

function renderGate() {
    return render(
        <AwaitingOrganizationGate>
            <p>tree</p>
        </AwaitingOrganizationGate>
    );
}

describe("AwaitingOrganizationGate", () => {
    beforeEach(() => {
        useAuthStore.getState().clearAuthSession();
        useAuthStore.setState({ authenticatedUser: null });
    });

    it("mounts the course only after the stored session has a resolved scope", () => {
        useAuthStore.getState().setAccessToken("previous-session");
        renderGate();
        expect(screen.getByRole("status")).toBeTruthy();
        expect(screen.queryByText("tree")).toBeNull();

        act(() => signIn("User", "u1"));
        expect(screen.getByText("tree")).toBeTruthy();
    });

    it("opens the product for a standalone account", () => {
        signIn("User", null);
        renderGate();
        expect(screen.getByText("tree")).toBeTruthy();
    });

    it("lets a user with an organization through", () => {
        signIn("User", "org-1");

        renderGate();

        expect(screen.getByText("tree")).toBeTruthy();
        expect(screen.queryByText(/Ждём приглашение/)).toBeNull();
    });

    /**
     * Platform roles are deliberately not bound to tenancy — they hold no membership anywhere, so
     * gating on `orgId` alone would lock Sellevate's own staff out of their own product.
     */
    it.each(["Admin", "SuperAdmin"] as const)(
        "lets platform staff (%s) through despite having no organization",
        (role) => {
            signIn(role, null);

            renderGate();

            expect(screen.getByText("tree")).toBeTruthy();
        }
    );

    /**
     * The gate must not become a second login redirect: an anonymous visitor is the api-client's
     * business, and the demo token has no user row at all.
     */
    it("leaves an unauthenticated visitor alone", () => {
        renderGate();

        expect(screen.getByText("tree")).toBeTruthy();
    });

});
