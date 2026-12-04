import { renderHook } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { useMainNavigation } from "@/features/layout/hooks/use-main-navigation";
import { useAuthStore } from "@/shared/stores/auth-store";

describe("main navigation", () => {
    beforeEach(() => useAuthStore.setState({ authenticatedUser: null }));

    it("puts the team in the third slot and moves companies to the secondary links for members", () => {
        useAuthStore.setState({ authenticatedUser: {
            id: "member", displayName: "Member", email: "", isOnboardingCompleted: true,
            orgId: "org", role: "User", orgRole: "Manager",
        } });
        const { result } = renderHook(useMainNavigation);
        const { rail, bottom, top } = result.current;

        expect(rail.map(item => item.href)).toEqual(["/tree", "/dialog", "/team", "/guidebook", "/friends", "/companies"]);
        expect(bottom.map(item => item.href)).toEqual(["/tree", "/dialog", "/team", "/friends", "/profile"]);
        expect(top.map(item => item.href)).toEqual(["/companies", "/guidebook", "/settings"]);
        expect(bottom[2].icon).toBe("briefcase");
        expect(top[0].icon).toBe("building");
    });

    it("keeps team links out of every menu for a signed-in personal learner", () => {
        useAuthStore.setState({ authenticatedUser: {
            id: "learner", displayName: "Learner", email: "", isOnboardingCompleted: true,
            orgId: "learner", role: "User", orgRole: null,
        } });
        const { result } = renderHook(useMainNavigation);
        const { rail, bottom, top } = result.current;

        expect(rail.map(item => item.href)).toEqual(["/tree", "/dialog", "/companies", "/guidebook", "/friends"]);
        expect(bottom.map(item => item.href)).toEqual(["/tree", "/dialog", "/companies", "/friends", "/profile"]);
        expect(top.map(item => item.href)).toEqual(["/guidebook", "/settings"]);
    });
});
