import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { NotificationBell } from "@/features/notifications/components/notification-bell";
import type { NotificationData } from "@/features/notifications/hooks/use-notifications";
import { apiClient } from "@/shared/api/api-client";

vi.mock("@/shared/api/api-client", () => ({
    apiClient: { get: vi.fn(), put: vi.fn(), delete: vi.fn() },
}));

const notice: NotificationData = {
    id: "n1", notificationType: "UserWelcome", title: "Welcome", body: "Welcome to the course",
    actionUrl: "/tree", relatedEntityId: null, isRead: false,
    createdAt: "2026-01-01T10:00:00Z", readAt: null,
};

function openInbox() {
    render(<QueryClientProvider client={new QueryClient()}>
        <NotificationBell />
    </QueryClientProvider>);
    fireEvent.click(screen.getByRole("button", { expanded: false }));
}

describe("notification inbox actions", () => {
    it("marks all read when the unread item is older than the listed page", async () => {
        vi.spyOn(navigator, "language", "get").mockReturnValue("en");
        let count = 1;
        vi.mocked(apiClient.get).mockImplementation(async path =>
            path.endsWith("unread-count") ? { count } : [{ ...notice, isRead: true }]);
        vi.mocked(apiClient.put).mockImplementation(async () => { count = 0; });

        openInbox();
        const all = await screen.findByRole("button", { name: "Mark all as read" });
        await waitFor(() => expect(all).toBeEnabled());
        fireEvent.click(all);
        await waitFor(() => expect(all).toBeDisabled());
        expect(apiClient.put).toHaveBeenCalledWith("/notifications/read-all", {});
        expect(screen.getByRole("button", { expanded: true })).toHaveAccessibleName("Notifications");
    });

    it.each([
        ["en", "Mark as read", "Delete notification", "No notifications yet"],
        ["ru", "Отметить как прочитанное", "Удалить уведомление", "Пока нет уведомлений"],
    ])("reads and deletes one item without opening its link in %s", async (locale, mark, remove, empty) => {
        vi.spyOn(navigator, "language", "get").mockReturnValue(locale);
        let rows = [{ ...notice }];
        vi.mocked(apiClient.get).mockImplementation(async path =>
            path.endsWith("unread-count") ? { count: rows.filter(row => !row.isRead).length } : rows);
        vi.mocked(apiClient.put).mockImplementation(async () => { rows = [{ ...notice, isRead: true }]; });
        vi.mocked(apiClient.delete).mockImplementation(async () => { rows = []; });

        openInbox();
        fireEvent.click(await screen.findByRole("button", { name: `${mark} — Welcome` }));
        await waitFor(() => expect(screen.queryByRole("button", { name: `${mark} — Welcome` })).toBeNull());
        expect(apiClient.put).toHaveBeenCalledWith("/notifications/n1/read", {}, { keepalive: true });
        fireEvent.click(screen.getByRole("button", { name: `${remove} — Welcome` }));
        expect(await screen.findByText(empty)).toBeVisible();
        expect(apiClient.delete).toHaveBeenCalledWith("/notifications/n1");
    });
});
