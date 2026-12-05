"use client";

import { useInterfaceText } from "@/shared/hooks/use-interface-text";
import { Card, CardContent } from "@/shared/components/card";
import { ErrorState } from "@/shared/components/error-state";
import { WorkspacePageHeader as PageHeader } from "@/features/org-shell/components/workspace-page-header";
import { Skeleton } from "@/shared/components/skeleton";
import { useAiUsageReport } from "@/features/org-usage/hooks/use-ai-usage-report";
import { QuotaStateBanner } from "@/features/org-usage/components/quota-state-banner";
import { QuotaMeters } from "@/features/org-usage/components/quota-meters";
import { ModelUsageTable } from "@/features/org-usage/components/model-usage-table";
import { describeCallCount, formatTotalCost, formatUsagePeriodLabel, formatWholeNumberRu } from "@/features/org-usage/lib/format-usage";

/**
 * O17 «Расход ИИ» (docs/product/team.md §2). Read-only by design: a quota is what the
 * organization bought, and `GET`/`PUT /admin/ai-quota` are `RequirePlatformAdministrator` — a РОП
 * raising their own limit would be a purchase disguised as an administrative action, so this screen
 * never calls those two routes and has no control that would.
 */
export default function OrganizationUsagePage() {
    const text = useInterfaceText();
    const { data: report, isLoading, isError, refetch } = useAiUsageReport();

    if (isLoading) {
        return (
            <>
                <PageHeader title={text("Расход ИИ", "AI usage")} subtitle={text("Загрузка расхода за текущий месяц…", "Loading usage for this month…")} />
                <div className="flex flex-col gap-4">
                    <Skeleton height={96} rounded={16} />
                    <Skeleton height={160} rounded={16} />
                    <Skeleton height={220} rounded={16} />
                </div>
            </>
        );
    }

    if (isError || !report) {
        return (
            <>
                <PageHeader title={text("Расход ИИ", "AI usage")} />
                <ErrorState
                    title={text("Не удалось загрузить расход", "Couldn’t load usage")}
                    message={text("Проверьте подключение и попробуйте снова.", "Check your connection and try again.")}
                    onRetry={() => refetch()}
                />
            </>
        );
    }

    return (
        <>
            <PageHeader title={`${text("Расход ИИ", "AI usage")} · ${formatUsagePeriodLabel(report.periodKey, text)}`} />

            <QuotaStateBanner quotaState={report.quotaState} />

            <Card className="mb-6">
                <CardContent style={{ marginTop: 0 }}>
                    <QuotaMeters report={report} />
                </CardContent>
            </Card>

            <p className="text-sm text-ink-3 mb-6">
                {describeCallCount(report.llmCallCount, text)} {text("модели · символов синтеза", "to language models · synthesized characters")}{" "}
                {formatWholeNumberRu(report.speechCharacters)}
            </p>

            <h2 className="text-xs font-medium text-ink-3 uppercase tracking-wide mb-3">{text("По моделям", "By model")}</h2>
            <ModelUsageTable models={report.models} currency={report.currency} />

            <p className="text-sm text-ink-3 mt-4">
                {formatTotalCost(report.estimatedCost, report.hasUnpricedModels, report.currency, text)}
            </p>
        </>
    );
}
