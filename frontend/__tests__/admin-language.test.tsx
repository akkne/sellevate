import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, expect, it, vi } from "vitest";
import { AdminLanguageSwitch } from "@/features/admin/components/admin-language-switch";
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
            <AdminLanguageSwitch />
            <ImportPanel title="JSON" getTemplate={() => []} templateFilename="example.json"
                onImport={async () => ({ created: 0, updated: 0, errors: [] })} />
        </QueryClientProvider>
    );
}

it("defaults to Russian and switches an open import form, including its validation, without losing the draft", async () => {
    vi.spyOn(navigator, "language", "get").mockReturnValue("en-US");
    const user = userEvent.setup();
    const view = renderImport();
    expect(screen.getByRole("button", { name: "Русский", pressed: true })).toBeVisible();

    const draft = '{"title": "Save",';
    const input = screen.getByRole("textbox");
    fireEvent.change(input, { target: { value: draft } });
    await user.click(screen.getByRole("button", { name: "Импорт" }));
    expect(screen.getByRole("alert")).toHaveTextContent(/Проверьте синтаксис JSON/);

    const english = screen.getByRole("button", { name: "English" });
    english.focus();
    await user.keyboard("{Enter}");
    expect(screen.getByRole("group", { name: "Language" })).toContainElement(english);
    expect(english).toHaveAttribute("aria-pressed", "true");
    expect(screen.getByRole("textbox")).toBe(input);
    expect(input).toHaveValue(draft);
    expect(screen.getByRole("alert")).toHaveTextContent(/Invalid JSON/);
    expect(screen.getByRole("button", { name: "Download template" })).toBeVisible();

    view.unmount();
    renderImport();
    expect(screen.getByRole("button", { name: "English", pressed: true })).toBeVisible();
    await user.click(screen.getByRole("button", { name: "Русский" }));
    expect(screen.getByRole("button", { name: "Скачать шаблон" })).toBeVisible();
});

it("preserves field values and identifiers when translating server validation", () => {
    const name = "Save {0} $&";
    const diagnostic = `Skill '${name}' not found.`;
    expect(formatAdminError(diagnostic, getAdminText("ru"))).toBe(`Навык «${name}» не найден.`);
    expect(formatAdminError(diagnostic, getAdminText("en"))).toBe(diagnostic);
});
