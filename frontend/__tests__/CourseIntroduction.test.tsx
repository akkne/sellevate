import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { fireEvent, render, screen } from "@testing-library/react";
import { afterEach, expect, it, vi } from "vitest";
import { CourseIntroduction } from "@/features/skills/components/course-introduction";
import { apiClient } from "@/shared/api/api-client";

afterEach(() => vi.restoreAllMocks());

it.each([
    ["ru-RU", "Обучение by Sellevate", "Начать первый урок"],
    ["en-US", "Training by Sellevate", "Start the first lesson"],
])("opens lesson one only after acknowledgment and skips the introduction on a new device (%s)", async (locale, title, action) => {
    vi.spyOn(navigator, "language", "get").mockReturnValue(locale);
    let required = true;
    vi.spyOn(apiClient, "get").mockImplementation(async () => required);
    const save = vi.spyOn(apiClient, "put").mockRejectedValueOnce(new Error("offline")).mockImplementation(async () => { required = false; });
    const open = () => render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
        <CourseIntroduction lessonId="first" firstLesson exitHref="/tree"><h1>Lesson content</h1></CourseIntroduction>
    </QueryClientProvider>);
    const first = open();
    expect(await screen.findByRole("heading", { name: title })).toHaveFocus();
    expect(screen.getAllByRole("listitem")).toHaveLength(4);
    expect(screen.queryByText("Lesson content")).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: action }));
    expect(await screen.findByRole("alert")).toBeVisible();
    fireEvent.click(screen.getByRole("button", { name: action }));
    expect(await screen.findByText("Lesson content")).toBeVisible();
    expect(save).toHaveBeenLastCalledWith("/lessons/first/introduction", {});
    first.unmount();
    open();
    expect(await screen.findByText("Lesson content")).toBeVisible();
    expect(screen.queryByRole("button", { name: action })).toBeNull();
});
