"use client";

import { Icon } from "@/shared/components/icon";

export const PEOPLE_READ_ONLY_MESSAGE =
    "Состав команды назначает суперадминистратор платформы.";

export function ReadOnlyNotice() {

    return (
        <div
            className="mb-6 flex items-start gap-3 rounded-xl px-4 py-3"
            style={{ background: "var(--bg-2)", border: "1px solid var(--line)" }}
            role="status"
        >
            <Icon name="lock" size="sm" className="mt-0.5 shrink-0 text-ink-3" />
            <div className="min-w-0">
                <p className="text-sm text-ink">{PEOPLE_READ_ONLY_MESSAGE}</p>
            </div>
        </div>
    );
}
