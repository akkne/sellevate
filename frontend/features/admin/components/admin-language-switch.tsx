"use client";

import { useAdminText } from "../hooks/use-admin-text";
import { setAdminLanguage } from "../lib/admin-language-preference";

const languages = { ru: "Русский", en: "English" } as const;

export function AdminLanguageSwitch() {
    const tr = useAdminText();
    return (
        <div role="group" aria-label={tr("Language")} className="inline-flex shrink-0 rounded-lg border border-line bg-bg-2 p-0.5">
            {(["ru", "en"] as const).map(language => (
                <button
                    key={language}
                    type="button"
                    lang={language}
                    aria-pressed={tr.language === language}
                    onClick={() => setAdminLanguage(language)}
                    className="min-h-8 rounded-md px-2.5 text-xs font-medium text-ink-3 aria-pressed:bg-surface aria-pressed:text-ink aria-pressed:shadow-sm focus-visible:outline-2 focus-visible:outline-primary"
                >
                    {languages[language]}
                </button>
            ))}
        </div>
    );
}
