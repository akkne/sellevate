"use client";

import { useInterfaceText } from "@/shared/hooks/use-interface-text";
import { useOrganizationWorkspace } from "@/features/org-shell/hooks/use-organization-workspace";
import Link from "next/link";
import { useMemo, useState } from "react";
import { Button } from "@/shared/components/button";
import { CardSkeleton } from "@/shared/components/card";
import { EmptyState } from "@/shared/components/empty-state";
import { ErrorState } from "@/shared/components/error-state";
import { WorkspacePageHeader as PageHeader } from "@/features/org-shell/components/workspace-page-header";
import { Skeleton, SkeletonList } from "@/shared/components/skeleton";
import { useTeamSkillMap } from "@/features/org-shell/hooks/use-team-directory";
import { SkillGapPanel } from "@/features/org-team/components/skill-gap-panel";
import { SkillHeatMap } from "@/features/org-team/components/skill-heat-map";
import { TeamWindowSelector } from "@/features/org-team/components/team-window-selector";
import {
    DEFAULT_TEAM_WINDOW_DAYS,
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

/**
 * O1 «Команда» — the screen the РОП opens weekly (docs/product/team.md, O1).
 *
 * It answers two questions in one scroll: where the team sags, and what to do about it right now.
 * The suggestion panel sits above the heat map deliberately — roadmap 40.31 asks for the red cell
 * and the button that acts on it to be in one field of view.
 *
 * One window selector drives both reads. A map drawn over ninety days beside advice computed over
 * thirty would be a contradiction with nothing on screen able to explain it.
 */
export default function OrganizationTeamPage() {
    const text = useInterfaceText();
    const workspace = useOrganizationWorkspace();
    const [windowDays, setWindowDays] = useState<TeamWindowDays>(DEFAULT_TEAM_WINDOW_DAYS);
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

    if (isLoading) {
        return (
            <>
                <PageHeader title={text("Команда", "Team results")} />
                <Skeleton height={28} width={280} />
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
                <PageHeader title={text("Команда", "Team results")} />
                <ErrorState
                    message={text("Не удалось прочитать данные команды. Карта и предложения считаются по одному окну, поэтому загружаются вместе.", "Couldn’t load team results. The map and suggestions use the same reporting period.")}
                    onRetry={retry}
                />
            </>
        );
    }

    const summary = summarizeTeamWindow(skillMap, mergedRoster.rows.length);
    const inManagement = workspace === "/team/manage";
    const hasAnyPractice = skillMap.stages.length > 0;

    return (
        <>
            <PageHeader
                title={text("Команда", "Team results")}
                subtitle={inManagement ? text(`Данные с ${formatWindowStartDate(skillMap.windowStart)}`, `Since ${new Date(skillMap.windowStart).toLocaleDateString("en-US", {month: "long", day: "numeric", year: "numeric"})}`) : subtitle}
                action={<TeamWindowSelector value={windowDays} onChange={setWindowDays} />}
            />

            {inManagement && <dl className="mb-6 grid grid-cols-3 divide-x divide-white/20 overflow-hidden rounded-xl bg-studio-ink text-white">
                {([
                    [text("Участники", "People"), summary.memberCount],
                    [text("Попытки", "Attempts"), summary.attemptCount],
                    [text("Этапы с практикой", "Stages practiced"), skillMap.stages.filter(stage => stage.attemptCount > 0).length],
                ] as const).map(([label, count]) => (
                    <div key={label} className="flex min-w-0 flex-col-reverse justify-end gap-2 px-3 py-4 sm:px-5">
                        <dt className="text-xs leading-tight font-semibold sm:text-sm">{label}</dt>
                        <dd className="text-[clamp(1.7rem,4vw,3rem)] leading-none font-extrabold tracking-tight text-studio-lime tabular-nums">{count}</dd>
                    </div>
                ))}
            </dl>}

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
                    title={text("Пока никто из команды не решал упражнения", "No one on the team has tried an exercise yet")}
                    description={
                        mergedRoster.rows.length > 0
                            ? text(`Тепловая карта появится после первых попыток — обычно это первая неделя после выдачи задания. В компании ${formatCountWithNoun(mergedRoster.rows.length, PERSON_PLURAL_FORMS)}, и ни у кого пока нет ни одной попытки.`, `The map will appear after the first attempts. None of the ${mergedRoster.rows.length} team members have practiced yet.`)
                            : text("Тепловая карта появится после первых попыток — обычно это первая неделя после выдачи задания.", "The map appears after the first attempts, usually in the week following an assignment.")
                    }
                    action={
                        <Link href={`${workspace}/assignments/new`}>
                            <Button variant="primary">{text("Создать задание", "Create assignment")}</Button>
                        </Link>
                    }
                />
            )}
        </>
    );
}
