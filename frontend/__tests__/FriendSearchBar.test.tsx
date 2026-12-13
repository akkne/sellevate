import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, expect, it, vi } from "vitest";
import { FriendSearchBar } from "@/features/friends/components/user-search-bar";
import { apiClient } from "@/shared/api/api-client";

afterEach(() => {
    cleanup();
    vi.restoreAllMocks();
});

it.each([
    ["ru-RU", "Добавить", "Заявка отправлена"],
    ["en-US", "Добавить", "Заявка отправлена"],
])("submits a touch selection after the input loses focus in %s", async (locale, add, sent) => {
    vi.spyOn(navigator, "language", "get").mockReturnValue(locale);
    const person = { userId: "peer", nickname: "friend", displayName: "Friend" };
    const post = vi.spyOn(apiClient, "post").mockResolvedValue({ friendshipId: "request" });
    vi.spyOn(apiClient, "get").mockImplementation(async () => [
        { ...person, friendshipStatus: post.mock.calls.length ? "pending_outgoing" : "none" },
    ]);
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(<QueryClientProvider client={client}><FriendSearchBar onChatClick={vi.fn()} /></QueryClientProvider>);

    const search = screen.getByRole("searchbox");
    fireEvent.change(search, { target: { value: "@friend" } });
    const button = await screen.findByRole("button", { name: add });

    fireEvent.pointerDown(button, { pointerType: "touch" });
    fireEvent.blur(search, { relatedTarget: null });
    fireEvent.click(screen.getByRole("button", { name: add }));
    expect(await screen.findByText(sent)).toBeVisible();
    expect(post).toHaveBeenCalledExactlyOnceWith("/friends/requests", { addresseeId: "peer", nickname: "@friend" });

    fireEvent.pointerDown(document.body);
    expect(screen.queryByText(sent)).toBeNull();
    fireEvent.click(search);
    expect(screen.getByText(sent)).toBeVisible();
    fireEvent.keyDown(search, { key: "Escape" });
    expect(screen.queryByText(sent)).toBeNull();
});
