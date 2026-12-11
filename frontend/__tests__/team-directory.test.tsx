import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { expect, it, vi } from "vitest";
import { TeamDirectory } from "@/features/team/components/team-directory";

const members = ["Мария", "Саша", "Ирина", "Анна", "Денис", "Павел", "Дарья", "Лев"].map((displayName, index) => ({
    displayName, userId: String(index), isLeader: index === 0,
}));

function renderDirectory(people: typeof members, locale: string) {
    vi.spyOn(navigator, "language", "get").mockReturnValue(locale);
    const client = new QueryClient({ defaultOptions: { queries: { staleTime: Infinity } } });
    client.setQueryData(["team-directory", "org", "1"], people);
    render(<QueryClientProvider client={client}><TeamDirectory orgId="org" userId="1" isLeader={false} /></QueryClientProvider>);
}

it("filters both groups by name and restores the roster when the search is cleared", async () => {
    const user = userEvent.setup();
    renderDirectory(members, "ru-RU");
    const directory = within(screen.getByRole("complementary", { name: "Состав команды" }));
    const search = directory.getByRole("searchbox", { name: "Поиск по имени" });
    await user.type(search, " сАш ");
    expect(directory.getAllByRole("listitem")).toHaveLength(1);
    expect(directory.getByText("Вы")).toBeInTheDocument();
    expect(directory.queryByText("Руководители")).not.toBeInTheDocument();
    await user.type(search, "zzz");
    expect(directory.getByRole("status")).toHaveTextContent("Участников с таким именем нет.");
    await user.clear(search);
    expect(directory.getAllByRole("listitem")).toHaveLength(8);
    expect(directory.getByText("Мария")).toBeInTheDocument();
});

it("shows the role groups and the viewer in a Russian roster in an English browser", () => {
    renderDirectory(members.slice(1, 2), "en-US");
    expect(screen.queryByRole("searchbox")).not.toBeInTheDocument();
    expect(screen.getByText("В команде пока нет руководителя.")).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Коллеги" })).toBeInTheDocument();
    expect(screen.getByText("Вы")).toBeInTheDocument();
});
