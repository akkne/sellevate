"use client";

import type { InterfaceText } from "@/shared/utils/interface-text";
import { useInterfaceText } from "@/shared/hooks/use-interface-text";
import { DataTable, type Column } from "@/shared/components/data-table";
import { EmptyState } from "@/shared/components/empty-state";
import { describeUsageKind } from "@/features/org-usage/constants/usage-dictionary";
import {
    describeCallCount,
    formatModelCost,
    formatWholeNumberRu,
} from "@/features/org-usage/lib/format-usage";
import type { AiSpendModelLine, AiSpendReport } from "@/features/org-usage/hooks/use-ai-usage-report";

interface ModelUsageTableProps {
    models: AiSpendModelLine[];
    currency: AiSpendReport["currency"];
    isLoading?: boolean;
}

function describeUnits(line: AiSpendModelLine, text: InterfaceText): string {
    if (line.kind === "llm") {
        return `${formatWholeNumberRu(line.promptTokens)} + ${formatWholeNumberRu(line.completionTokens)} ${text("токенов", "tokens")}`;
    }
    return `${formatWholeNumberRu(line.speechCharacters)} ${text("символов", "characters")}`;
}

/**
 * Per-model breakdown of the month's spend (docs/product/team.md O17 «ПО МОДЕЛЯМ»). An
 * empty organization — no calls yet this month — gets an explanation of the section instead of a
 * bare table, matching every other list in this panel.
 */
export function ModelUsageTable({ models, currency, isLoading = false }: ModelUsageTableProps) {
    const text = useInterfaceText();
    const columns: Column<AiSpendModelLine>[] = [
        {
            key: "model",
            header: text("Модель", "Model"),
            render: (line) => <span className="font-medium text-ink">{line.model}</span>,
        },
        {
            key: "kind",
            header: text("Тип", "Type"),
            render: (line) => describeUsageKind(line.kind, text),
        },
        {
            key: "units",
            header: text("Расход", "Usage"),
            render: line => describeUnits(line, text),
        },
        {
            key: "calls",
            header: text("Вызовы", "Calls"),
            align: "right",
            render: (line) => describeCallCount(line.callCount, text),
        },
        {
            key: "cost",
            header: text("Стоимость", "Cost"),
            align: "right",
            render: (line) => (
                <span className="tnum" style={{ fontFamily: "var(--font-mono)" }}>
                    {formatModelCost(line.estimatedCost, currency, text)}
                </span>
            ),
        },
    ];

    return (
        <DataTable
            columns={columns}
            rows={models}
            rowKey={(line) => `${line.model}-${line.kind}`}
            isLoading={isLoading}
            empty={
                <EmptyState
                    icon="zap"
                    title={text("В этом месяце расхода ещё не было", "No usage this month")}
                    description={text("Как только команда начнёт разговоры или запустит генерацию контента, расход по каждой модели появится здесь.", "Usage by model will appear after your team starts conversations or generates content.")}
                />
            }
        />
    );
}
