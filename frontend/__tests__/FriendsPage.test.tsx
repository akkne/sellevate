import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, expect, it, vi } from "vitest";
import FriendsPage from "@/app/(main)/friends/page";
import { apiClient } from "@/shared/api/api-client";

vi.mock("next/navigation", () => ({
    useSearchParams: () => new URLSearchParams(window.location.search),
}));

afterEach(() => {
    cleanup();
    vi.restoreAllMocks();
    window.history.replaceState(null, "", "/");
});

function renderFriends(path: string) {
    window.history.replaceState(null, "", path);
    vi.spyOn(apiClient, "get").mockImplementation(async path =>
        path === "/chat/conversations" ? [{ conversationId: "chat-1", friendDisplayName: "Alex" }] : []);
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    return render(<FriendsPage />, {
        wrapper: ({ children }) => <QueryClientProvider client={client}>{children}</QueryClientProvider>,
    });
}

it("keeps the friends list in browser history when opening a chat", async () => {
    const page = renderFriends("/friends?view=list");
    const previousLength = window.history.length;
    fireEvent.click(await screen.findByRole("button", { name: /Alex/ }));
    expect(window.history.length).toBe(previousLength + 1);
    expect(window.location.search).toBe("?view=list&conv=chat-1");

    page.rerender(<FriendsPage />);
    const popped = new Promise<void>(resolve => window.addEventListener("popstate", () => resolve(), { once: true }));
    await act(async () => {
        fireEvent.click(screen.getByRole("button", { name: /Back to chats|Назад к чатам/ }));
        await popped;
    });
    expect(window.location.search).toBe("?view=list");
});

it.each([
    ["ru-RU", "Назад к чатам", "Активность друзей", "Пока ничего нет"],
    ["en-US", "Back to chats", "Friend activity", "No activity yet"],
])("closes a directly linked chat and shows the activity feed in %s", async (locale, back, activity, empty) => {
    vi.spyOn(navigator, "language", "get").mockReturnValue(locale);
    const page = renderFriends("/friends?view=list&conv=chat-1#friends");
    const previousLength = window.history.length;
    fireEvent.click(await screen.findByRole("button", { name: back }));
    expect(window.location.pathname + window.location.search + window.location.hash).toBe("/friends?view=list#friends");
    expect(window.history.length).toBe(previousLength);

    page.rerender(<FriendsPage />);
    expect(screen.queryByRole("log")).toBeNull();
    expect(screen.getByRole("heading", { name: activity })).toBeVisible();
    expect(await screen.findByText(empty)).toBeVisible();
});
