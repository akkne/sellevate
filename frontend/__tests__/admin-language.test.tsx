import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, expect, it, vi } from "vitest";
import { ImportPanel } from "@/features/admin/components/import-panel";
import { formatAdminError } from "@/features/admin/lib/admin-error-text";
import { getAdminText } from "@/features/admin/lib/admin-language";

afterEach(() => {
    cleanup();
    localStorage.clear();
    vi.restoreAllMocks();
});

function renderImport() {
    return render(
        <QueryClientProvider client={new QueryClient()}>
            <ImportPanel title="JSON" getTemplate={() => []} templateFilename="example.json"
                onImport={async () => ({ created: 0, updated: 0, errors: [] })} />
        </QueryClientProvider>
    );
}

it("keeps the import form and validation in Russian with a legacy English preference", async () => {
    vi.spyOn(navigator, "language", "get").mockReturnValue("en-US");
    const user = userEvent.setup();
    localStorage.setItem("sellevate.admin.language", "en");
    renderImport();

    const draft = '{"title": "Save",';
    const input = screen.getByRole("textbox");
    fireEvent.change(input, { target: { value: draft } });
    await user.click(screen.getByRole("button", { name: "Импорт" }));
    expect(screen.getByRole("alert")).toHaveTextContent(/Проверьте синтаксис JSON/);

    expect(input).toHaveValue(draft);
    expect(screen.getByRole("button", { name: "Скачать шаблон" })).toBeVisible();
});

it("preserves field values and identifiers when translating server validation", () => {
    const name = "Save {0} $&";
    const diagnostic = `Skill '${name}' not found.`;
    expect(formatAdminError(diagnostic, getAdminText())).toBe(`Навык «${name}» не найден.`);
});
