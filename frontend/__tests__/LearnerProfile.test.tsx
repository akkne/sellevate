import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, expect, it, vi } from "vitest";
import ProfilePage from "@/app/(main)/profile/page";

afterEach(() => vi.restoreAllMocks());

it.each([
    { locale: "ru-RU", title: "Профиль", avatar: "Сменить аватар", edit: "Редактировать профиль", voice: "Время звонков", path: "Обучение by Sellevate" },
    { locale: "en-US", title: "Profile", avatar: "Change avatar", edit: "Edit profile", voice: "Call time", path: "Training by Sellevate" },
])("shows the profile card and opens the avatar editor in $locale", async ({ locale, title, avatar, edit, voice, path }) => {
    vi.spyOn(navigator, "language", "get").mockReturnValue(locale);
    const client = new QueryClient({ defaultOptions: { queries: { staleTime: Infinity } } });
    client.setQueryData(["profile"], { displayName: "Alex", email: "alex@example.test", persona: "sdr" });
    client.setQueryData(["skills"], [{ skillId: "course-1", slug: "sales-basics", completedLessonCount: 7 }]);
    client.setQueryData(["skill-topics", "course-1"], [{ topicId: "topic-1", orderInSkill: 1, title: "Вести разговор по телефону" }]);
    client.setQueryData(["lessons", "sales-basics"], [{ topicOrder: 1, status: "completed" }, { topicOrder: 1, status: "available" }]);
    client.setQueryData(["skills", "progress-summary"], { averageExerciseScore: 82 });
    client.setQueryData(["voice", "usage"], { accountLimitSeconds: 300, accountRemainingSeconds: 125, dailyLimitSeconds: 1800, dailyUsedSeconds: 60, monthlyLimitSeconds: 0 });
    render(<QueryClientProvider client={client}><ProfilePage /></QueryClientProvider>);

    expect(screen.getByRole("heading", { name: title, level: 1 })).toBeVisible();
    const card = within(screen.getByRole("region", { name: "Alex" }));
    expect(card.getAllByRole("definition").map(node => node.textContent)).toEqual(["82%", "7"]);
    expect(screen.getByRole("region", { name: voice })).toBeVisible();
    expect(screen.getByRole("link", { name: new RegExp(path) })).toHaveAttribute("href", "/tree");

    expect(screen.getByText("2:05")).toBeVisible();
    const block = screen.getByRole("link", { name: /Вести разговор по телефону|Lead a phone conversation/ });
    expect(block).toHaveAttribute("href", "/tree?skill=sales-basics&block=topic-1");
    expect(block).toHaveTextContent("1 / 2");

    await userEvent.click(card.getByRole("button", { name: avatar }));
    const editor = within(await screen.findByRole("dialog", { name: edit }));
    expect(editor.getAllByRole("button", { pressed: false }).length).toBeGreaterThan(0);
});
