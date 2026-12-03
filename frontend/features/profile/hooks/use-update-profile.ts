import { useMutation, useQueryClient } from "@tanstack/react-query";
import { apiClient } from "@/shared/api/api-client";

export interface UpdateProfilePayload {
    displayName: string;
    persona: string | null;
}

type ProfileChanges = {
    details?: UpdateProfilePayload;
    avatar: File | string | null;
};

async function loadPreset(src: string): Promise<File> {
    const response = await fetch(src);
    if (!response.ok) throw new Error("Avatar image unavailable");
    return new File([await response.blob()], "avatar.png", { type: "image/png" });
}

export function useUpdateProfile() {
    const queryClient = useQueryClient();
    return useMutation({
        mutationFn: async ({ details, avatar }: ProfileChanges) => {
            const file = typeof avatar === "string" ? await loadPreset(avatar) : avatar;
            if (details) await apiClient.put<void>("/profile", details);
            if (file) {
                const body = new FormData();
                body.append("file", file);
                await apiClient.postFile("/avatars", body);
            }
        },
        onSettled: () => queryClient.invalidateQueries({ queryKey: ["profile"] }),
    });
}
