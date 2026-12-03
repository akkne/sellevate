import { useState, useRef } from "react";
import { useQueryClient } from "@tanstack/react-query";
import { useHydrated } from "@/shared/hooks/use-hydrated";
import { apiClient } from "@/shared/api/api-client";

interface AvatarUploadResult {
    avatarUrl: string;
}

export interface UseAvatarUploadReturn {
    version: number;
    uploading: boolean;
    uploadError: string | null;
    fileInputRef: React.RefObject<HTMLInputElement | null>;
    openFilePicker: () => void;
    selectPreset: (src: string) => Promise<void>;
    handleFileChange: (e: React.ChangeEvent<HTMLInputElement>) => void;
}

export function useAvatarUpload(): UseAvatarUploadReturn {
    const [version, setVersion] = useState(0);
    const [uploading, setUploading] = useState(false);
    const [uploadError, setUploadError] = useState<string | null>(null);
    const fileInputRef = useRef<HTMLInputElement | null>(null);
    const english = useHydrated() && navigator.language.toLowerCase().startsWith("en");
    const queryClient = useQueryClient();

    function openFilePicker() {
        fileInputRef.current?.click();
    }

    async function handleFileChange(e: React.ChangeEvent<HTMLInputElement>) {
        const file = e.target.files?.[0];
        if (!file) return;

        // Reset so the same file can be re-selected if needed
        e.target.value = "";

        await upload(() => Promise.resolve(file));
    }

    async function selectPreset(src: string) {
        await upload(async () => {
            const response = await fetch(src);
            if (!response.ok) throw new Error(english ? "Could not load avatar" : "Не удалось загрузить аватар");
            return new File([await response.blob()], "avatar.png", { type: "image/png" });
        });
    }

    async function upload(getFile: () => Promise<File>) {
        setUploadError(null);
        setUploading(true);

        try {
            const formData = new FormData();
            formData.append("file", await getFile());
            await apiClient.postFile<AvatarUploadResult>("/avatars", formData);
            setVersion((v) => v + 1);
            await queryClient.invalidateQueries({ queryKey: ["profile"] });
        } catch (err) {
            setUploadError(
                err instanceof Error ? err.message : (english ? "Could not upload photo" : "Не удалось загрузить фото")
            );
        } finally {
            setUploading(false);
        }
    }

    return { version, uploading, uploadError, fileInputRef, openFilePicker, handleFileChange, selectPreset };
}
