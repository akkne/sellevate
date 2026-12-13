"use client";

import { useOrganizationWorkspace } from "@/features/org-shell/hooks/use-organization-workspace";
import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { Suspense, useMemo, useState } from "react";
import { TeamLink } from "@/features/team/components/team-section";
import { CardSkeleton } from "@/shared/components/card";
import { EmptyState } from "@/shared/components/empty-state";
import { ErrorState } from "@/shared/components/error-state";
import { PageHeader } from "@/shared/components/page-header";
import { SkeletonList } from "@/shared/components/skeleton";
import { useTeamSkillMap } from "@/features/org-shell/hooks/use-team-directory";
import { SkillGapPanel } from "@/features/org-team/components/skill-gap-panel";
import { SkillHeatMap } from "@/features/org-team/components/skill-heat-map";
import { TeamWindowSelector } from "@/features/org-team/components/team-window-selector";
import {
    generationFromResultsHref,
    readTeamWindow,
    teamResultsHref,
    type TeamWindowDays,
} from "@/features/org-team/constants/team-window";
import { useOrganizationRoster } from "@/features/org-team/hooks/use-organization-roster";
import { useTeamSkillGaps } from "@/features/org-team/hooks/use-team-skill-gaps";
import type { HeatMapAxis } from "@/features/org-team/utils/heat-map-matrix";
import { mergeTeamRoster } from "@/features/org-team/utils/team-roster";
import {
    ATTEMPT_PLURAL_FORMS,
    PERSON_PLURAL_FORMS,
    formatCountWithNoun,
    formatWindowStartDate,
    summarizeTeamWindow,
} from "@/features/org-team/utils/team-summary";

const HEAT_MAP_SKELETON_ROW_COUNT = 8;

function TeamResults() {
    const workspace = useOrganizationWorkspace();
    const search = useSearchParams();
    const windowDays = readTeamWindow(search.get("days"));
    const setWindowDays = (days: TeamWindowDays) => {
        window.history.replaceState(null, "", teamResultsHref(workspace, days));
    };
    const [heatMapAxis, setHeatMapAxis] = useState<HeatMapAxis>("stages");

    const skillMapQuery = useTeamSkillMap(windowDays);
    const skillGapsQuery = useTeamSkillGaps(windowDays);
    const rosterQuery = useOrganizationRoster();

    const skillMap = skillMapQuery.data;

    const mergedRoster = useMemo(
        () => (skillMap ? mergeTeamRoster(skillMap, rosterQuery.data ?? null) : null),
        [skillMap, rosterQuery.data]
    );

    const subtitle = useMemo(() => {
        if (!skillMap || !mergedRoster) return undefined;
        const summary = summarizeTeamWindow(skillMap, mergedRoster.rows.length);
        return [
            `Данные с ${formatWindowStartDate(skillMap.windowStart)}`,
            formatCountWithNoun(summary.memberCount, PERSON_PLURAL_FORMS),
            formatCountWithNoun(summary.attemptCount, ATTEMPT_PLURAL_FORMS),
        ].join(" · ");
    }, [skillMap, mergedRoster]);

    const isLoading = skillMapQuery.isLoading || skillGapsQuery.isLoading;
    const hasFailed = skillMapQuery.isError || skillGapsQuery.isError;

    const retry = () => {
        void skillMapQuery.refetch();
        void skillGapsQuery.refetch();
        void rosterQuery.refetch();
    };

    const header = (
        <>
            <PageHeader
                title={workspace === "/team/manage" ? "Результаты команды" : "Команда"}
                subtitle={subtitle}
                action={<TeamWindowSelector value={windowDays} onChange={setWindowDays} />}
            />
            {workspace === "/team/manage" && (
                <nav aria-label="Управление командой" className="mb-6 grid gap-x-4 sm:grid-cols-2 xl:grid-cols-4">
                    <TeamLink href={`${workspace}/assignments?from=results&days=${windowDays}`} icon="book">Все задания</TeamLink>
                    <TeamLink href={`${workspace}/dialogs`} icon="message">Разговоры команды</TeamLink>
                    <TeamLink href={generationFromResultsHref(workspace, windowDays)} icon="layers">Все прогоны</TeamLink>
                    <TeamLink href={`${workspace}/content`} icon="folder">Контент</TeamLink>
                </nav>
            )}
        </>
    );

    if (isLoading) {
        return (
            <>
                {header}
                <div className="mt-6 flex flex-col gap-3">
                    <CardSkeleton lines={3} showHeader={false} />
                    <CardSkeleton lines={2} showHeader={false} />
                </div>
                <div className="mt-8">
                    <SkeletonList count={HEAT_MAP_SKELETON_ROW_COUNT} rowHeight={40} />
                </div>
            </>
        );
    }

    if (hasFailed || !skillMap || !skillGapsQuery.data || !mergedRoster) {
        return (
            <>
                {header}
                <ErrorState
                    message="Не удалось загрузить результаты команды за выбранный период."
                    onRetry={retry}
                />
            </>
        );
    }

    const hasAnyPractice = skillMap.stages.length > 0;

    return (
        <>
            {header}

            {hasAnyPractice ? (
                <>
                    <SkillGapPanel skillGaps={skillGapsQuery.data} windowDays={windowDays} />
                    <SkillHeatMap
                        skillMap={skillMap}
                        rows={mergedRoster.rows}
                        isRosterKnown={mergedRoster.isRosterKnown}
                        axis={heatMapAxis}
                        onAxisChange={setHeatMapAxis}
                    />
                </>
            ) : (
                <EmptyState
                    icon="target"
                    title="За выбранный период нет попыток"
                    description={
                        mergedRoster.rows.length > 0
                            ? `В команде ${formatCountWithNoun(mergedRoster.rows.length, PERSON_PLURAL_FORMS)}. Выберите другой период или создайте задание.`
                            : "Результаты появятся после первых попыток команды."
                    }
                    action={
                        <Link href={`${workspace}/assignments/new`} className="inline-flex min-h-10 items-center rounded-lg bg-primary px-4 font-bold text-on-primary">
                            Создать задание
                        </Link>
                    }
                />
            )}
        </>
    );
}

export default function OrganizationTeamPage() {
    return <Suspense><TeamResults /></Suspense>;
}
