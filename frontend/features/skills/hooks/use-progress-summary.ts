import { useQuery } from "@tanstack/react-query";
import { apiClient } from "@/shared/api/api-client";

/**
 * `/skills/progress-summary` uses recorded lessons and grades.
 * The legacy progress fields in `/profile` are placeholders.
 *
 * `averageExerciseScore` is `null` when nothing has been completed yet, which the UI must render as
 * "—" rather than as 0%.
 */
export interface LearningProgressSummary {
    completedSkillCount: number;
    totalSkillCount: number;
    completedLessonCount: number;
    averageExerciseScore: number | null;
}

export function useProgressSummary() {
    return useQuery({
        queryKey: ["skills", "progress-summary"],
        queryFn: () => apiClient.get<LearningProgressSummary>("/skills/progress-summary"),
    });
}
