"use client";

import {
    TEAM_WINDOW_DAY_OPTIONS,
    TEAM_WINDOW_LABELS,
    type TeamWindowDays,
} from "@/features/org-team/constants/team-window";

interface TeamWindowSelectorProps {
    value: TeamWindowDays;
    onChange: (windowDays: TeamWindowDays) => void;
}

export function TeamWindowSelector({ value, onChange }: TeamWindowSelectorProps) {
    return (
        <fieldset className="flex flex-wrap items-center gap-3">
            <legend className="sr-only">Период результатов</legend>
            <span aria-hidden="true" className="text-sm text-ink-3">Период</span>
            <div className="inline-flex gap-1 rounded-xl border border-line bg-bg-2 p-1">
                {TEAM_WINDOW_DAY_OPTIONS.map(days => (
                    <label key={days} className="cursor-pointer text-ink-2">
                        <input
                            type="radio"
                            name="team-period"
                            className="peer sr-only"
                            checked={days === value}
                            onChange={() => onChange(days)}
                        />
                        <span className="flex min-h-9 items-center rounded-lg px-3 text-xs font-medium peer-checked:bg-ink peer-checked:text-bg peer-focus-visible:outline-2 peer-focus-visible:outline-primary">
                            {TEAM_WINDOW_LABELS[days]}
                        </span>
                    </label>
                ))}
            </div>
        </fieldset>
    );
}
