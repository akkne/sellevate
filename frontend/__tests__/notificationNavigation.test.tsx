import { fireEvent, render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import MessagesPage from "@/app/(main)/inbox/messages/page";
import { NotificationCard } from "@/features/notifications/components/notification-card";
import type { NotificationData, NotificationTypeKey } from "@/features/notifications/hooks/use-notifications";
import { notificationHref } from "@/features/notifications/notification-href";

const conversations = vi.hoisted(() => vi.fn());
vi.mock("@/features/friends/hooks/use-chat", () => ({ useConversations: conversations }));
vi.mock("@/features/friends/components/chat-window", () => ({
    RailChatView: ({ conversationId, onBack }: { conversationId: string; onBack: () => void }) =>
        <><div role="log">{conversationId}</div><button onClick={onBack}>Назад к чатам</button></>,
}));
vi.mock("next/navigation", () => ({
    useSearchParams: () => new URLSearchParams(location.search),
}));

const chat: NotificationData = {
    id: "notice-1", notificationType: "ChatMessageReceived", title: "New message", body: "Alex",
    relatedEntityId: "chat-1", actionUrl: "/friends/chat/chat-1", createdAt: new Date().toISOString(),
    isRead: false, readAt: null,
};

describe("notification destinations", () => {
    beforeEach(() => {
        window.history.replaceState(null, "", "/");
        vi.spyOn(navigator, "language", "get").mockReturnValue("en");
    });

    it.each<[NotificationTypeKey, string | null, string | null, string]>([
        ["ChatMessageReceived", "chat-1", "/friends/chat/chat-1", "/inbox/messages?conversation=chat-1"],
        ["ChatMessageReceived", null, "/friends?conv=chat-2", "/inbox/messages?conversation=chat-2"],
        ["ChatMessageReceived", null, null, "/inbox/messages?sender=Alex"],
        ["FriendRequestReceived", "request-2", "/friends?tab=requests", "/inbox/requests?request=request-2"],
        ["FriendRequestAccepted", null, "/friends/person-1", "/inbox/requests?contact=person-1"],
        ["AssignmentIssued", "work-1", "/team/homework", "/team/homework?assignment=work-1"],
        ["AssignmentDeadlineApproaching", "work-2:2026-12-05", "/tree?assignment=work-2", "/team/homework?assignment=work-2"],
        ["AssignmentReminder", null, "/tree?assignment=work-3", "/team/homework?assignment=work-3"],
        ["DiscussReplyReceived", "reply-4", "/discuss/thread-1", "/discuss/thread-1#reply-reply-4"],
        ["DialogReviewCommented", "note-2", null, "/dialog-reviews?note=note-2"],
        ["DialogReviewResolved", null, "/dialog-reviews?note=note-3", "/dialog-reviews?note=note-3"],
        ["DialogReviewDisputed", "note-4", "/admin/dialog-reviews?note=note-4", "/admin/dialog-reviews?note=note-4"],
        ["AssignmentDeadlineDigest", "work-4:date", "/admin/assignments/work-4?action=remind&scope=not_started", "/admin/assignments/work-4?action=remind&scope=not_started"],
        ["CompanyFollowUpDue", "company-1:date", null, "/companies/company-1"],
        ["CompanyFollowUpDue", "company-2:date", "//example.org", "/companies/company-2"],
        ["UserWelcome", "person-1", "/", "/tree"],
    ])("%s links to %s using the stored event", (notificationType, relatedEntityId, actionUrl, expected) => {
        expect(notificationHref({ ...chat, notificationType, relatedEntityId, actionUrl })).toBe(expected);
    });

    it.each([["ru", "Новое сообщение"], ["en", "Новое сообщение"]])("renders the entire notification as a named link in %s", (locale, title) => {
        vi.spyOn(navigator, "language", "get").mockReturnValue(locale);
        const read = vi.fn();
        const close = vi.fn();
        render(<NotificationCard notification={chat} onRead={read} onNavigate={close} onDelete={vi.fn()} deleting={false} markingRead={false} />);
        const link = screen.getByRole("link", { name: new RegExp(`${title}.*Alex`) });
        expect(link).toHaveAttribute("href", "/inbox/messages?conversation=chat-1");
        fireEvent.click(link, { ctrlKey: true });
        expect(read).toHaveBeenCalledWith(chat);
        expect(close).not.toHaveBeenCalled();
        fireEvent.click(link);
        expect(close).toHaveBeenCalledOnce();
    });

    it("resolves a legacy sender only when the conversation is unique", () => {
        window.history.replaceState(null, "", "/inbox/messages?sender=Alex");
        const one = { conversationId: "chat-1", friendDisplayName: "Alex" };
        conversations.mockReturnValue({ data: [one] });
        const view = render(<MessagesPage />);
        expect(screen.getByRole("log")).toHaveTextContent("chat-1");
        conversations.mockReturnValue({ data: [one, { ...one, conversationId: "chat-2" }] });
        view.rerender(<MessagesPage />);
        expect(screen.queryByRole("log")).toBeNull();
        expect(screen.getAllByRole("link", { name: "Alex" }).map(link => link.getAttribute("href")))
            .toEqual(["/inbox/messages?conversation=chat-1", "/inbox/messages?conversation=chat-2"]);
    });

    it("clears the selected conversation when returning to the chat list", () => {
        window.history.replaceState(null, "", "/inbox/messages?conversation=chat-1");
        conversations.mockReturnValue({ data: [] });
        const view = render(<MessagesPage />);
        fireEvent.click(screen.getByRole("button", { name: "Назад к чатам" }));
        expect(location.pathname + location.search).toBe("/inbox/messages");
        view.rerender(<MessagesPage />);
        expect(screen.getByRole("heading", { name: "Чаты" })).toBeVisible();
    });
});
