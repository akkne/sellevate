import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { useState } from "react";
import { expect, it } from "vitest";
import { AssignmentContentPicker } from "@/features/org-assignments/components/assignment-content-picker";
import type { AssignmentContentDraftItem } from "@/features/org-assignments/utils/content-draft";

function Form() {
    const [items, setItems] = useState<AssignmentContentDraftItem[]>([]);
    return <AssignmentContentPicker items={items} onChange={setItems} />;
}

it("keeps earlier lesson choices visible while picking, collapsing and reopening lessons", async () => {
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    const lessons = [
        { id: "opening", title: "Начало разговора" },
        { id: "questions", title: "Вопросы клиенту" },
    ];
    const source = ["org", "assignment-sources"];
    client.setQueryData([...source, "lessons"], lessons);
    for (const lesson of lessons) {
        client.setQueryData([...source, "lesson-versions", lesson.id], [
            { id: lesson.id + "-v1", versionNumber: 1, status: "published" },
        ]);
    }

    render(<QueryClientProvider client={client}><Form /></QueryClientProvider>);
    const user = userEvent.setup();
    const open = screen.getByRole("button", { name: "+ Упражнения из урока" });
    await user.click(open);
    const dialog = within(screen.getByRole("dialog"));
    const first = dialog.getByRole("button", { name: /Начало разговора/ });
    await user.click(first);
    await user.click(dialog.getByRole("button", { name: "Выбрать версию 1" }));
    await user.click(dialog.getByRole("button", { name: /Вопросы клиенту/ }));
    expect(first).toHaveAttribute("aria-expanded", "true");
    await user.click(dialog.getByRole("button", { name: "Выбрать версию 1" }));
    await user.click(first);
    expect(first).toHaveAccessibleName(/Выбрано/);
    const summary = dialog.getByRole("list", { name: "Выбранные материалы" });
    expect(within(summary).getAllByRole("listitem")).toHaveLength(2);
    await user.click(dialog.getByRole("button", { name: "Добавить (2)" }));
    expect(within(screen.getByRole("list", { name: "Материалы задания" })).getAllByRole("listitem")).toHaveLength(2);

    await user.click(open);
    expect(screen.getByRole("button", { name: /Начало разговора.*В задании/ })).toHaveAttribute("aria-expanded", "false");
    expect(screen.getByRole("button", { name: /Вопросы клиенту.*В задании/ })).toBeVisible();
});
