import { render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import TeamPage from "@/app/(main)/team/page";
import HomeworkPage from "@/app/(main)/team/homework/page";
import { useAuthStore, type OrgRole } from "@/shared/stores/auth-store";

const assignments = vi.hoisted(() => ({ personal: vi.fn(), organization: vi.fn() }));
vi.mock("next/navigation", () => ({ useSearchParams: () => new URLSearchParams(location.search) }));
vi.mock("@/features/assignments/hooks/use-assignments", () => ({
    useActiveAssignments: assignments.personal,
    describeCompletionRule: () => "",
}));
vi.mock("@/features/org-assignments/hooks/use-org-assignments", () => ({
    useOrganizationAssignments: assignments.organization,
}));
vi.mock("@/features/team/components/team-directory", () => ({ TeamDirectory: () => null }));

vi.mock("@/features/skills/hooks/use-progress-summary", () => ({
    useProgressSummary: () => ({ data: { completedLessonCount: 7, completedSkillCount: 1, totalSkillCount: 2, averageExerciseScore: null } }),
}));
vi.mock("@/features/skills/hooks/use-course-path", () => ({
    useCoursePath: () => ({
        course: { skillId: "course", slug: "sales-basics", title: "Training by Sellevate" },
        blocks: [{ topicId: "opening", number: 1, title: "Opening", lessons: [{ lessonId: "a", status: "completed" }, { lessonId: "b", status: "available" }] }],
        lessons: { data: [{ status: "completed" }, { status: "available" }] },
    }),
}));

function signIn(orgRole: OrgRole) {
    useAuthStore.setState({
        accessToken: "test",
        authenticatedUser: { id: "member", email: "", displayName: "Member", orgId: "team", role: "User", orgRole, isOnboardingCompleted: true },
    });
}

describe("Team workspace", () => {
    beforeEach(() => {
        vi.clearAllMocks();
        window.history.replaceState(null, "", "/");
        vi.spyOn(navigator, "language", "get").mockReturnValue("en-US");
    });
    it("opens only the homework named by the notification and handles an expired target", () => {
        signIn("Manager");
        const work = { id: "first", title: "First task", content: [], attemptCount: 0 };
        assignments.personal.mockReturnValue({ data: [work, { ...work, id: "second", title: "Second task" }], isFetchedAfterMount: true });
        window.history.replaceState(null, "", "/team/homework?assignment=second");
        const view = render(<HomeworkPage />);
        expect(screen.getByRole("heading", { name: "Second task" })).toBeVisible();
        expect(screen.queryByText("First task")).toBeNull();
        expect(screen.getByRole("link", { name: "All assignments" })).toHaveAttribute("href", "/team/homework");
        assignments.personal.mockReturnValue({ data: [work], isFetchedAfterMount: true });
        view.rerender(<HomeworkPage />);
        expect(screen.getByRole("status")).toHaveTextContent("This assignment is no longer in your active list.");
        expect(screen.queryByText("First task")).toBeNull();
    });
    it("shows personal results on the overview and assignments in their own tab", () => {
        signIn("Manager");
        assignments.personal.mockReturnValue({ data: [], isPending: false, isFetchedAfterMount: true });
        const view = render(<TeamPage />);
        expect(screen.getByText("7")).toBeTruthy();
        expect(screen.getByRole("link", { name: "Block 1 · Opening" })).toHaveAttribute("href", "/tree?skill=sales-basics&block=opening");
        expect(screen.getByText("1 / 2")).toBeInTheDocument();
        expect(screen.queryByText(/skills mastered|progress by skill/i)).toBeNull();
        expect(screen.getByText("—")).toBeTruthy();
        expect(screen.getByRole("link", { name: "My homework" })).toHaveAttribute("href", "/team/homework");
        expect(assignments.personal).not.toHaveBeenCalled();
        expect(screen.getByRole("link", { name: "My reviews" }).getAttribute("href")).toBe("/dialog-reviews");
        view.rerender(<HomeworkPage />);
        expect(screen.getByText("No active assignments")).toBeTruthy();
        expect(screen.getByRole("link", { name: "My homework" })).toHaveAttribute("aria-current", "page");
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
        expect(screen.getByRole("link", { name: "Results by sales stage" })).toHaveAttribute("href", "/team/manage");
        expect(screen.getByRole("link", { name: "Assign work" }).getAttribute("href")).toBe("/team/manage/assignments/new");
        expect(assignments.personal).not.toHaveBeenCalled();
    });
});
