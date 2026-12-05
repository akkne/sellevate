import { setAdminLanguage } from "@/features/admin/lib/admin-language-preference";
import { fireEvent, render, screen } from "@testing-library/react";
import { beforeEach, expect, it, vi } from "vitest";
import { TeamMembershipEditor } from "@/features/admin/components/team-membership-editor";
import type { TeamMembership } from "@/features/admin/hooks/use-platform-team-members";

const fixture = vi.hoisted(() => ({ active: [] as TeamMembership[], mutate: vi.fn(), reset: vi.fn() }));
vi.mock("@/features/admin/hooks/use-organizations", () => ({
    usePlatformOrganizations: () => ({ data: [{ id: "team", name: "Sales", status: "Active" }] }),
}));
vi.mock("@/features/admin/hooks/use-platform-team-members", () => ({
    usePlatformTeamMembers: () => ({ data: fixture.active }),
    useSetTeamMembership: () => ({ mutate: fixture.mutate, reset: fixture.reset }),
}));
beforeEach(() => {
    fixture.active = [];
    vi.clearAllMocks();
});
it("assigns a registered user as a leader from the Russian form", () => {
    setAdminLanguage("ru");
    render(<TeamMembershipEditor userId="learner" />);
    expect(screen.getByRole("button", { name: "Сохранить команду" })).toBeDisabled();
    fireEvent.change(screen.getByRole("combobox", { name: "Команда" }), { target: { value: "team" } });
    fireEvent.change(screen.getByRole("combobox", { name: "Роль в команде" }), { target: { value: "TenancyAdmin" } });
    fireEvent.click(screen.getByRole("button", { name: "Сохранить команду" }));
    expect(fixture.mutate).toHaveBeenCalledWith({ organizationId: "team", role: "TenancyAdmin" }, expect.anything());
});
it("returns a member to personal practice from the English form", () => {
    setAdminLanguage("en");
    fixture.active = [{ userId: "learner", organizationId: "team", role: "Manager" }];
    render(<TeamMembershipEditor userId="learner" />);
    expect(screen.getByRole("combobox", { name: "Team role" })).toHaveValue("Manager");
    fireEvent.change(screen.getByRole("combobox", { name: "Team" }), { target: { value: "" } });
    fireEvent.click(screen.getByRole("button", { name: "Save team" }));
    expect(fixture.mutate).toHaveBeenCalledWith(null, expect.anything());
});
