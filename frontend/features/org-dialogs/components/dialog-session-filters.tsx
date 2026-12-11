"use client";

import { Select } from "@/shared/components/input";
import {
    DEFAULT_PANEL_SCORE_CEILING,
    PANEL_SCORE_CEILING_CHOICES,
} from "@/features/org-dialogs/lib/dialog-score";

export interface DialogScenarioOption {
    modeId: string;
    title: string;
}

export interface DialogSessionFilterSelection {
    userId: string | null;
    modeId: string | null;
    maximumPanelScore: number | null;
}

interface DialogSessionFiltersProps {
    memberOptions: { userId: string; displayName: string }[];
    scenarioOptions: DialogScenarioOption[];
    selection: DialogSessionFilterSelection;
    onChange: (selection: DialogSessionFilterSelection) => void;
}

export function DialogSessionFilters({
    memberOptions,
    scenarioOptions,
    selection,
    onChange,
}: DialogSessionFiltersProps) {
    return (
        <fieldset className="mb-5 grid gap-3 sm:grid-cols-[1fr_1.2fr_1fr]">
            <legend className="sr-only">Фильтры разговоров</legend>
            <div className="min-w-0">
                <Select
                    label="Менеджер"
                    aria-label="Менеджер"
                    inputSize="sm"
                    value={selection.userId ?? ""}
                    onChange={(changeEvent) =>
                        onChange({
                            ...selection,
                            userId: changeEvent.target.value || null,
                        })
                    }
                >
                    <option value="">Все менеджеры</option>
                    {memberOptions.map((member) => (
                        <option key={member.userId} value={member.userId}>
                            {member.displayName}
                        </option>
                    ))}
                </Select>
            </div>

            <div className="min-w-0">
                <Select
                    label="Сценарий"
                    aria-label="Сценарий"
                    inputSize="sm"
                    value={selection.modeId ?? ""}
                    onChange={(changeEvent) =>
                        onChange({
                            ...selection,
                            modeId: changeEvent.target.value || null,
                        })
                    }
                >
                    <option value="">Все сценарии</option>
                    {scenarioOptions.map((scenario) => (
                        <option key={scenario.modeId} value={scenario.modeId}>
                            {scenario.title}
                        </option>
                    ))}
                </Select>
            </div>

            <div className="min-w-0">
                <Select
                    label="Оценка не выше"
                    aria-label="Оценка не выше"
                    inputSize="sm"
                    value={
                        selection.maximumPanelScore === null
                            ? ""
                            : String(selection.maximumPanelScore)
                    }
                    onChange={(changeEvent) =>
                        onChange({
                            ...selection,
                            maximumPanelScore: changeEvent.target.value
                                ? Number(changeEvent.target.value)
                                : null,
                        })
                    }
                >
                    <option value="">Любая оценка</option>
                    {PANEL_SCORE_CEILING_CHOICES.map((ceiling) => (
                        <option key={ceiling} value={ceiling}>
                            {ceiling}
                            {ceiling === DEFAULT_PANEL_SCORE_CEILING ? " (по умолчанию)" : ""}
                        </option>
                    ))}
                </Select>
            </div>
        </fieldset>
    );
}
