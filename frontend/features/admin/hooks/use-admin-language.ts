"use client";

import { createContext, useContext, useSyncExternalStore } from "react";
import { getAdminLanguage, subscribeToAdminLanguage, type AdminLanguage } from "../lib/admin-language-preference";

// The organization editor reuses the platform controls inside its Russian-language shell.
export const EditorLanguageContext = createContext<AdminLanguage | null>(null);
const serverLanguage = () => "ru" as const;

export function useAdminLanguage() {
    const override = useContext(EditorLanguageContext);
    const preference = useSyncExternalStore(subscribeToAdminLanguage, getAdminLanguage, serverLanguage);
    return override ?? preference;
}
