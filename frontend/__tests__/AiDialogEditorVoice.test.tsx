import { fireEvent, render, screen } from "@testing-library/react";
import { afterEach, expect, it, vi } from "vitest";
import { AiDialogEditor } from "@/features/admin/components/exercise-editors/ai-dialog-editor";
import { emptyAiDialogue } from "@/features/admin/components/exercise-editors/types";

afterEach(() => vi.restoreAllMocks());

it.each(["ru-RU", "en-US"])("edits the partner voice in %s", (locale) => {
    vi.spyOn(navigator, "language", "get").mockReturnValue(locale);
    const onChange = vi.fn();
    const content = { ...emptyAiDialogue(), persona: "Ирина" };
    render(<AiDialogEditor content={content} onChange={onChange} />);

    const select = screen.getByRole("combobox", { name: "Голос собеседника" });
    expect(select).toHaveValue("");
    expect(screen.getByRole("option", { name: "Мужской" })).toHaveValue("male");
    expect(screen.getByRole("option", { name: "Женский" })).toHaveValue("female");
    fireEvent.change(select, { target: { value: "female" } });
    expect(onChange).toHaveBeenCalledWith({ ...content, partner_voice: "female" });
});
