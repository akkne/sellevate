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

it("keeps earlier lesson choices visible when selecting lessons directly and reopening the picker", async () => {
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    const lessons = [
        { id: "opening", title: "Начало разговора", assignmentReference: "opening-v2" },
        { id: "questions", title: "Вопросы клиенту", assignmentReference: "questions-v1" },
    ];
    const source = ["org", "assignment-sources"];
    client.setQueryData([...source, "lessons"], lessons);
    render(<QueryClientProvider client={client}><Form /></QueryClientProvider>);
    const user = userEvent.setup();
    const open = screen.getByRole("button", { name: "+ Упражнения из урока" });
    await user.click(open);
    const dialog = within(screen.getByRole("dialog"));
    const first = dialog.getByRole("button", { name: /Начало разговора/ });
    await user.click(first);
    await user.click(dialog.getByRole("button", { name: /Вопросы клиенту/ }));
    expect(first).toHaveAttribute("aria-pressed", "true");
    expect(dialog.queryByText(/верси[яию]/i)).toBeNull();
    await user.click(first);
    expect(first).toHaveAttribute("aria-pressed", "false");
    await user.click(first);
    const summary = dialog.getByRole("list", { name: "Выбранные материалы" });
    expect(within(summary).getAllByRole("listitem")).toHaveLength(2);
    await user.click(dialog.getByRole("button", { name: "Добавить (2)" }));
    expect(within(screen.getByRole("list", { name: "Материалы задания" })).getAllByRole("listitem")).toHaveLength(2);

    await user.click(open);
    expect(screen.getByRole("button", { name: /Начало разговора.*В задании/ })).toBeDisabled();
    expect(screen.getByRole("button", { name: /Вопросы клиенту.*В задании/ })).toBeVisible();
});
