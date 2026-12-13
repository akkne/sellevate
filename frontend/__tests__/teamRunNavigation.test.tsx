import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen } from "@testing-library/react";
import { expect, it, vi } from "vitest";
import { useSearchParams } from "next/navigation";
import GenerationRunPage from "@/app/(org)/org/content/generation/[jobId]/page";
import GenerationRunsPage from "@/app/(org)/org/content/generation/page";
import { OrganizationWorkspace } from "@/features/org-shell/hooks/use-organization-workspace";

vi.mock("next/navigation", () => ({
    useParams: () => ({ jobId: "example-run" }),
    useRouter: () => ({ push: vi.fn(), replace: vi.fn() }),
    useSearchParams: vi.fn(),
}));

vi.mock("@/shared/api/api-client", async (importOriginal) => ({
    ...await importOriginal<typeof import("@/shared/api/api-client")>(),
    apiClient: { get: () => Promise.resolve(null) },
}));

it.each([
    ["К результатам команды", "/team/manage?days=14", GenerationRunPage, "from=results&days=14"],
    ["К прогонам", "/team/manage/content/generation?from=results&days=3", GenerationRunPage, "from=results-list&days=3"],
    ["К прогонам", "/team/manage/content/generation", GenerationRunPage, ""],
    ["К результатам команды", "/team/manage?days=3", GenerationRunsPage, "from=results&days=3"],
    ["Контент", "/team/manage/content", GenerationRunsPage, ""],
] as const)("возвращает по ссылке «%s» на %s", (label, href, Page, query) => {
    vi.mocked(useSearchParams).mockReturnValue(new URLSearchParams(query) as ReturnType<typeof useSearchParams>);
    render(
        <QueryClientProvider client={new QueryClient()}>
            <OrganizationWorkspace.Provider value="/team/manage">
                <Page />
            </OrganizationWorkspace.Provider>
        </QueryClientProvider>
    );
    expect(screen.getByRole("link", { name: label })).toHaveAttribute("href", href);
});
