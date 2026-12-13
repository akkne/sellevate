export const TEAM_WINDOW_DAY_OPTIONS = [3, 7, 14] as const;
export type TeamWindowDays = (typeof TEAM_WINDOW_DAY_OPTIONS)[number];
export const DEFAULT_TEAM_WINDOW_DAYS: TeamWindowDays = 7;

export const TEAM_WINDOW_LABELS: Record<TeamWindowDays, string> = {
    3: "3 дня",
    7: "7 дней",
    14: "14 дней",
};

export function readTeamWindow(value: string | null): TeamWindowDays {
    return TEAM_WINDOW_DAY_OPTIONS.find(days => String(days) === value) ?? DEFAULT_TEAM_WINDOW_DAYS;
}

export function teamResultsHref(workspace: string, days: TeamWindowDays) {
    return days === DEFAULT_TEAM_WINDOW_DAYS ? workspace : `${workspace}?days=${days}`;
}

export function generationFromResultsHref(workspace: string, days: TeamWindowDays, jobId?: string) {
    const path = jobId ? `/content/generation/${jobId}` : "/content/generation";
    return `${workspace}${path}?from=results&days=${days}`;
}
