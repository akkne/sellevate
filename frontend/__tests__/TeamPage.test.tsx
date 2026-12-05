import { render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import TeamPage from "@/app/(main)/team/page";
import HomeworkPage from "@/app/(main)/team/homework/page";
import { useAuthStore, type OrgRole } from "@/shared/stores/auth-store";

const assignments = vi.hoisted(() => ({ personal: vi.fn(), organization: vi.fn(), summary: vi.fn() }));
vi.mock("next/navigation", () => ({ useSearchParams: () => new URLSearchParams(location.search) }));
vi.mock("@/features/assignments/hooks/use-assignments", () => ({
    useActiveAssignments: assignments.personal,
    useMyAssignmentSummary: assignments.summary,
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
    it("opens the named homework and keeps its personal result available after completion", () => {
        signIn("Manager");
        const work = { id: "first", title: "First task", content: [], attemptCount: 0 };
        assignments.personal.mockReturnValue({ data: [work, { ...work, id: "second", title: "Second task" }], isFetchedAfterMount: true });
        window.history.replaceState(null, "", "/team/homework?assignment=second");
        const view = render(<HomeworkPage />);
        expect(screen.getByRole("heading", { name: "Second task" })).toBeVisible();
        expect(screen.queryByText("First task")).toBeNull();
        expect(screen.getByRole("link", { name: "All assignments" })).toHaveAttribute("href", "/team/homework");
        expect(assignments.summary).not.toHaveBeenCalled();
        assignments.personal.mockReturnValue({ data: [work], isFetchedAfterMount: true });
        assignments.summary.mockReturnValue({ data: { title: "Second task", assignmentStatus: "closed", progressStatus: "completed", attemptCount: 2, bestScore: 90 } });
        view.rerender(<HomeworkPage />);
        expect(assignments.summary).toHaveBeenCalledWith("second");
        expect(screen.getByRole("heading", { name: "Second task" })).toBeVisible();
        expect(screen.getByText("Completed")).toBeVisible();
        expect(screen.getByText(/Best score 90/)).toBeVisible();
        assignments.summary.mockReturnValue({ data: null });
        view.rerender(<HomeworkPage />);
        expect(screen.getByRole("status")).toHaveTextContent("This assignment is no longer available.");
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
