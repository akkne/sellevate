export type AdminLanguage = "ru" | "en";
const STORAGE_KEY = "sellevate.admin.language";
const listeners = new Set<() => void>();
let temporaryLanguage: AdminLanguage | undefined;

export function getAdminLanguage(): AdminLanguage {
    if (temporaryLanguage) return temporaryLanguage;
    if (typeof window === "undefined") return "ru";
    try {
        return window.localStorage.getItem(STORAGE_KEY) === "en" ? "en" : "ru";
    } catch {
        return "ru";
    }
}

function notifyListeners() {
    listeners.forEach(listener => listener());
}

function onStorage(event: StorageEvent) {
    if (event.key === STORAGE_KEY || event.key === null) {
        temporaryLanguage = undefined;
        notifyListeners();
    }
}

export function subscribeToAdminLanguage(listener: () => void) {
    if (listeners.size === 0) window.addEventListener("storage", onStorage);
    listeners.add(listener);
    return () => {
        listeners.delete(listener);
        if (listeners.size === 0) window.removeEventListener("storage", onStorage);
    };
}

export function setAdminLanguage(language: AdminLanguage) {
    try {
        window.localStorage.setItem(STORAGE_KEY, language);
        temporaryLanguage = undefined;
    } catch {
        temporaryLanguage = language;
    }
    notifyListeners();
}
