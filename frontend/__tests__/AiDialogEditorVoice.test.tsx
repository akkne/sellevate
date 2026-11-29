import { fireEvent, render, screen } from "@testing-library/react";
import { afterEach, expect, it, vi } from "vitest";
import { AiDialogEditor } from "@/features/admin/components/exercise-editors/ai-dialog-editor";
import { emptyAiDialogue } from "@/features/admin/components/exercise-editors/types";

afterEach(() => vi.restoreAllMocks());

it.each([
    ["ru-RU", "Голос собеседника", "Мужской", "Женский"],
    ["en-US", "Character voice", "Male", "Female"],
])("edits the partner voice in %s", (locale, label, male, female) => {
    vi.spyOn(navigator, "language", "get").mockReturnValue(locale);
    const onChange = vi.fn();
    const content = { ...emptyAiDialogue(), persona: "Ирина" };
    render(<AiDialogEditor content={content} onChange={onChange} />);

    const select = screen.getByRole("combobox", { name: label });
    expect(select).toHaveValue("");
    expect(screen.getByRole("option", { name: male })).toHaveValue("male");
    expect(screen.getByRole("option", { name: female })).toHaveValue("female");
    fireEvent.change(select, { target: { value: "female" } });
    expect(onChange).toHaveBeenCalledWith({ ...content, partner_voice: "female" });
});
