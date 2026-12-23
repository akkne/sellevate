import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen, within } from "@testing-library/react";
import { afterEach, expect, it, vi } from "vitest";
import DialogPage from "@/app/(main)/dialog/page";
import BundleModesPage from "@/app/(main)/dialog/[bundleId]/page";

vi.mock("next/navigation", () => ({
    useParams: () => ({ bundleId: "sales" }),
    useRouter: () => ({ replace: vi.fn() }),
    useSearchParams: () => new URLSearchParams(),
}));
afterEach(() => vi.restoreAllMocks());

it.each([
    ["ru-RU", "Открыть модуль", "Чат", "Звонок"],
    ["en-US", "Открыть модуль", "Чат", "Звонок"],
])("opens a module before offering the channels supported by each scenario (%s)", (locale, open, chat, call) => {
    vi.spyOn(navigator, "language", "get").mockReturnValue(locale);
    const client = new QueryClient({ defaultOptions: { queries: { staleTime: Infinity } } });
    const skillTitle = "Обучение by Sellevate";
    client.setQueryData(["dialog", "bundles"], [{ id: "sales", title: "Sales", description: "", skillTitle }]);
    client.setQueryData(["dialog", "sessions"], []);
    client.setQueryData(["dialog", "custom-scenario-mode"], { bundleId: "custom", modeId: "custom" });
    client.setQueryData(["dialog", "bundles", "sales", "modes"], [
        { id: "first", title: "First", voiceEnabled: true },
        { id: "second", title: "Second", voiceEnabled: false },
    ]);

    const view = render(<QueryClientProvider client={client}><DialogPage /></QueryClientProvider>);
    const card = within(screen.getByRole("listitem"));
    expect(card.queryByText(skillTitle)).not.toBeInTheDocument();
    expect(card.getAllByRole("link")).toHaveLength(1);
    expect(card.getByRole("link", { name: open + " — Sales" })).toHaveAttribute("href", "/dialog/sales");

    view.rerender(<QueryClientProvider client={client}><BundleModesPage /></QueryClientProvider>);
    const [first, second] = screen.getAllByRole("listitem").map(item => within(item));
    expect(first.getByRole("link", { name: chat + " — First" })).toHaveAttribute("href", "/dialog/sales/first");
    expect(first.getByRole("link", { name: call + " — First" })).toHaveAttribute("href", "/dialog/sales/first/voice");
    expect(second.getAllByRole("link")).toHaveLength(1);
    expect(second.getByRole("link", { name: chat + " — Second" })).toHaveAttribute("href", "/dialog/sales/second");
});
