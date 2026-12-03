import { render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import TeamPage from "@/app/(main)/team/page";
import { useAuthStore, type OrgRole } from "@/shared/stores/auth-store";

const assignments = vi.hoisted(() => ({ personal: vi.fn(), organization: vi.fn() }));
vi.mock("@/features/assignments/hooks/use-assignments", () => ({
    useActiveAssignments: assignments.personal,
}));
vi.mock("@/features/org-assignments/hooks/use-org-assignments", () => ({
    useOrganizationAssignments: assignments.organization,
}));
vi.mock("@/features/team/components/team-directory", () => ({ TeamDirectory: () => null }));

function signIn(orgRole: OrgRole) {
    useAuthStore.setState({
        accessToken: "test",
        authenticatedUser: { id: "member", email: "", displayName: "Member", orgId: "team", role: "User", orgRole, isOnboardingCompleted: true },
    });
}

describe("Team workspace", () => {
    beforeEach(() => {
        vi.clearAllMocks();
        vi.spyOn(navigator, "language", "get").mockReturnValue("en-US");
    });
    it("loads only personal assignments for a team member", () => {
        signIn("Manager");
        assignments.personal.mockReturnValue({ data: [], isPending: false });
        render(<TeamPage />);
        expect(screen.getByText("No active assignments")).toBeTruthy();
        expect(screen.getByRole("link", { name: "My reviews" }).getAttribute("href")).toBe("/dialog-reviews");
        expect(assignments.organization).not.toHaveBeenCalled();
    });
    it.each(["TenancyAdmin", "TenancySuperAdmin"] as const)("shows issued work and management actions for %s", role => {
        signIn(role);
        assignments.organization.mockReturnValue({ data: [
            { status: "active", assignedCount: 4, completedCount: 1 },
            { status: "draft", assignedCount: 8, completedCount: 0 },
        ] });
        render(<TeamPage />);
        expect(screen.getByText("25%")).toBeTruthy();
        expect(screen.getByRole("link", { name: "Assign work" }).getAttribute("href")).toBe("/org/assignments/new");
        expect(assignments.personal).not.toHaveBeenCalled();
    });
});
