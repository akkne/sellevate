import { useHydrated } from "@/shared/hooks/use-hydrated";

export function usePracticeLanguage() {
    return useHydrated() && navigator.language.toLowerCase().startsWith("en") ? "en" : "ru";
}
