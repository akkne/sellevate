import { useQuery } from "@tanstack/react-query";
import { apiClient } from "@/shared/api/api-client";
import { SKILL_STAGES, type SkillStageMeta } from "@/features/skills/constants/skill-stages";

export interface SkillTreeNode {
    skillId: string;
    slug: string;
    title: string;
    iconName: string;
    sortOrder: number;
    status: "locked" | "available" | "in_progress" | "completed";
    completedLessonCount: number;
    totalLessonCount: number;
    isLocked: boolean;
    stage: string;
    /** ISO-8601 UTC timestamp of last practice activity. null (or absent) means never practiced. */
    lastActivityAt: string | null;
}

export interface SkillTreeData {
    skillNodes: SkillTreeNode[];
    currentStreakDayCount: number;
    totalXpAmount: number;
    weeklyXpAmount: number;
    dailyXpAmount: number;
    dailyXpGoal: number;
}

export function useSkillTree() {
    return useQuery({
        queryKey: ["skill-tree"],
        queryFn: () => apiClient.get<SkillTreeData>("/skill-tree"),
    });
}

export interface SkillTopic {
    topicId: string;
    orderInSkill: number;
    title: string;
}

export function useSkillTopics(skillId: string | undefined) {
    return useQuery({
        queryKey: ["skill-topics", skillId],
        queryFn: () => apiClient.get<SkillTopic[]>(`/skills/${skillId}/topics`),
        enabled: !!skillId,
    });
}

/**
 * Returns the admin-configured funnel stages (label/accent/order) for grouping
 * skills on the tree. Falls back to the built-in {@link SKILL_STAGES} defaults
 * while loading, on error, or when none are configured.
 */
export function useSkillStages(): { stages: readonly SkillStageMeta[]; isLoading: boolean } {
    const query = useQuery({
        queryKey: ["skill-stages"],
        queryFn: () => apiClient.get<SkillStageMeta[]>("/skills/stages"),
    });
    const stages = query.data && query.data.length > 0 ? query.data : SKILL_STAGES;
    return { stages, isLoading: query.isLoading };
}

/** Returns ALL skills with current user's progress. Used for profile & tree. */
export function useSkills() {
    return useQuery({
        queryKey: ["skills"],
        queryFn: () => apiClient.get<SkillTreeNode[]>("/skills"),
    });
}
