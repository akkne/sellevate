import { useQuery } from "@tanstack/react-query";
import { resolveAvatarUrl } from "@/shared/utils/resolve-avatar-url";
import { apiClient } from "@/shared/api/api-client";

export interface UserProfileStats {
    displayName: string;
    nickname?: string | null;
    email: string;
    currentStreakDayCount: number;
    longestStreakDayCount: number;
    totalXpAmount: number;
    completedSkillCount: number;
    totalSkillCount: number;
    averageExerciseScore: number;
    persona: string | null;
    avatarUrl?: string | null;
}

export function useProfile() {
    const query = useQuery({
        queryKey: ["profile"],
        queryFn: () => apiClient.get<UserProfileStats>("/profile"),
    });
    const url = query.data?.avatarUrl;
    const avatarSrc = url ? resolveAvatarUrl(`${url}${url.includes("?") ? "&" : "?"}v=${query.dataUpdatedAt}`) : undefined;
    return { ...query, avatarSrc };
}
