import { describe, expect, it } from "vitest";
import { canManagePlatformUsers, hasTeamMembership, isOrganizationStaff, type OrgRole } from "@/shared/stores/auth-store";

const base = { id: "learner", email: "", displayName: "Learner", role: "User" as const, isOnboardingCompleted: true };
describe("team access", () => {
    it("keeps a personal training scope out of the team workspace", () => {
        expect(hasTeamMembership({ ...base, orgId: base.id, orgRole: null })).toBe(false);
        expect(hasTeamMembership(null)).toBe(false);
    });
    it.each(["Manager", "TenancyAdmin", "TenancySuperAdmin"] as OrgRole[])("admits assigned role %s", orgRole => {
        expect(hasTeamMembership({ ...base, orgId: "team", orgRole })).toBe(true);
        expect(hasTeamMembership({ ...base, orgRole })).toBe(false);
    });
    it("keeps team leadership independent of platform staffing privileges", () => {
        expect(isOrganizationStaff("Manager")).toBe(false);
        expect(isOrganizationStaff("TenancySuperAdmin")).toBe(true);
        expect(isOrganizationStaff("TenancyAdmin")).toBe(true);
        expect(canManagePlatformUsers("User")).toBe(false);
        expect(canManagePlatformUsers("Admin")).toBe(false);
        expect(canManagePlatformUsers("SuperAdmin")).toBe(true);
    });
});
