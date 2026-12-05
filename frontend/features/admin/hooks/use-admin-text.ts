"use client";

import { getAdminText } from "../lib/admin-language";
import { useAdminLanguage } from "./use-admin-language";

export function useAdminText() {
    return getAdminText(useAdminLanguage());
}
