import { fireEvent, render, screen, within } from "@testing-library/react";
import { beforeEach, expect, it, vi } from "vitest";
import TeamManagementLayout from "@/app/(main)/team/manage/layout";
import { WorkspacePageHeader } from "@/features/org-shell/components/workspace-page-header";
import { managementPrint, managementSection } from "@/features/org-shell/lib/management-sections";
import { Select, Textarea, TextInput } from "@/shared/components/input";
import { useAuthStore, type OrgRole } from "@/shared/stores/auth-store";

const location = vi.hoisted(() => ({ pathname: "/team/manage/content/adaptations/batch", replace: vi.fn() }));
vi.mock("next/navigation", () => ({
    usePathname: () => location.pathname,
    useRouter: () => location,
}));

function signIn(orgRole: OrgRole) {
    useAuthStore.setState({
        accessToken: "test",
        authenticatedUser: { id: "lead", email: "", displayName: "Lead", role: "User", orgId: "company", orgRole, isOnboardingCompleted: true },
    });
}

beforeEach(() => {
    location.replace.mockClear();
    signIn("TenancyAdmin");
});

it.each([
    ["ru-RU", "Разделы управления", "Контент", "Назад"],
    ["en-US", "Management sections", "Content", "Back"],
])("opens all sections from a nested page and restores keyboard focus in %s", (locale, menu, section, back) => {
    vi.spyOn(navigator, "language", "get").mockReturnValue(locale);
    render(<TeamManagementLayout><WorkspacePageHeader title="Команда" backHref="/team/manage/content" /></TeamManagementLayout>);
    expect(screen.getByRole("heading", { name: "Команда" })).toBeVisible();
    expect(screen.getByRole("link", { name: back })).toHaveAttribute("href", "/team/manage/content");
    const trigger = screen.getByRole("button", { name: menu });
    fireEvent.click(trigger);
    const navigation = screen.getByRole("navigation", { name: menu });
    expect(within(navigation).getAllByRole("link")).toHaveLength(9);
    const active = within(navigation).getByRole("link", { name: section });
    expect(active).toHaveAttribute("aria-current", "location");
    expect(active).toHaveAttribute("href", "/team/manage/content");
    active.focus();
    fireEvent.keyDown(active, { key: "Escape" });
    expect(trigger).toHaveFocus();
    expect(trigger).toHaveAttribute("aria-expanded", "false");
    expect(screen.queryByRole("navigation", { name: menu })).toBeNull();
});

it("routes employee deep links back to their team without mounting management", () => {
    signIn("Manager");
    render(<TeamManagementLayout><h1>Management</h1></TeamManagementLayout>);
    expect(location.replace).toHaveBeenCalledWith("/team");
    expect(screen.queryByRole("heading")).toBeNull();
});

it.each([
    ["/team/manage", "/org", "stopwatch"],
    ["/team/manage/assignments/new", "/org/assignments", "playbook"],
    ["/team/manage/dialogs/session", "/org/dialogs", "microphone"],
    ["/team/manage/content/overrides/lesson/id", "/org/content", "whistle"],
    ["/team/manage/content/lessons/id", "/org/content", "editions"],
])("selects the section and artwork for %s", (pathname, href, print) => {
    const active = managementSection(pathname);
    expect(active.href).toBe(href);
    expect(managementPrint(pathname, active.print)).toBe(print);
});

it("associates the visible form labels, hints and validation errors with each control", () => {
    render(<><TextInput label="Название" error="Введите название" /><Textarea label="Goal" hint="Optional" />
        <Select id="audience" label="Аудитория"><option>Команда</option></Select></>);
    expect(screen.getByRole("textbox", { name: "Название" })).toHaveAccessibleDescription("Введите название");
    expect(screen.getByRole("textbox", { name: "Название" })).toBeInvalid();
    expect(screen.getByRole("textbox", { name: "Goal" })).toHaveAccessibleDescription("Optional");
    expect(screen.getByRole("combobox", { name: "Аудитория" })).toHaveAttribute("id", "audience");
});
