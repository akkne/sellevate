import { useState } from "react";
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { afterEach, expect, it, vi } from "vitest";
import { EditProfileModal } from "@/features/profile/components/edit-profile-modal";
import { apiClient } from "@/shared/api/api-client";

vi.mock("@/shared/api/api-client", () => ({ apiClient: { put: vi.fn(), postFile: vi.fn() } }));

function Editor() {
    const [open, setOpen] = useState(true);
    return open ? <EditProfileModal initialName="Alex" initialPersona={null} avatarInitials="A"
        avatarSrc="/saved.png" onClose={() => setOpen(false)} /> : <button onClick={() => setOpen(true)}>Edit</button>;
}

function openEditor() {
    render(<QueryClientProvider client={new QueryClient()}><Editor /></QueryClientProvider>);
}

afterEach(() => {
    vi.restoreAllMocks();
    vi.clearAllMocks();
});

it("discards a draft preset on cancel, and uploads only the final choice on Save", async () => {
    const response = new Response();
    vi.spyOn(response, "blob").mockResolvedValue(new Blob(["png"], { type: "image/png" }));
    const fetch = vi.spyOn(globalThis, "fetch").mockResolvedValue(response);
    openEditor();
    fireEvent.click(screen.getByRole("button", { name: /Cat|Кот/ }));
    fireEvent.click(screen.getByRole("button", { name: /Cancel|Отмена/ }));
    fireEvent.click(screen.getByRole("button", { name: "Edit" }));
    expect(screen.getByRole("button", { name: /Cat|Кот/ })).toHaveAttribute("aria-pressed", "false");
    fireEvent.click(screen.getByRole("button", { name: /Fox|Лиса/ }));
    expect(fetch).not.toHaveBeenCalled();
    expect(apiClient.postFile).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole("button", { name: /Save|Сохранить/ }));
    await screen.findByText("Edit");
    expect(fetch).toHaveBeenCalledWith("/stock-avatars/avatar-04.png");
    expect(apiClient.postFile).toHaveBeenCalledTimes(1);
});

it("keeps a picked file for retry after a failed save", async () => {
    Object.defineProperty(URL, "createObjectURL", { configurable: true, value: () => "blob:avatar" });
    Object.defineProperty(URL, "revokeObjectURL", { configurable: true, value: vi.fn() });
    vi.mocked(apiClient.postFile).mockRejectedValueOnce(new Error("offline")).mockResolvedValueOnce({});
    openEditor();
    const file = new File(["photo"], "new.png", { type: "image/png" });
    fireEvent.change(screen.getByLabelText(/Change photo|Изменить фото/, { selector: "input" }), { target: { files: [file] } });
    expect(apiClient.postFile).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole("button", { name: /Save|Сохранить/ }));
    await screen.findByRole("alert");
    fireEvent.click(screen.getByRole("button", { name: /Save|Сохранить/ }));
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(vi.mocked(apiClient.postFile).mock.calls[1][1].get("file")).toBe(file);
});
