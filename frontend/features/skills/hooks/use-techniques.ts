import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { apiClient } from "@/shared/api/api-client";
import { useAuthStore } from "@/shared/stores/auth-store";
import { useGuidebookCopy } from "@/features/skills/constants/guidebook-copy";
import { toast } from "@/features/notifications/store/toast-store";

export interface TechniqueCard {
    id: string;
    slug: string;
    name: string;
    summary: string;
    tags: string[];
    primarySkillIconicName: string | null;
    primarySkillTitle: string | null;
    difficulty: number;
    difficultyName: string;
    sortOrder: number;
    masteryLevel: number;
    masteryPercent: number;
    hasDialog: boolean;
    hasCase: boolean;
    hasCoach: boolean;
    isNew: boolean;
    teamSource?: string | null;
}

export interface TechniqueDialogAnnotation {
    label: string;
    tone: string | null;
}

export interface TechniqueDialogTurn {
    orderIndex: number;
    side: "me" | "them" | string;
    text: string;
    annotations: TechniqueDialogAnnotation[];
}

export interface TechniqueCase {
    title: string;
    body: string;
    metrics: Record<string, unknown> | null;
}

export interface TechniqueCoachChallenge {
    label: string;
    kind: string | null;
    targetSlug: string | null;
}

export interface TechniqueCoach {
    avatarSeed: string;
    name: string;
    role: string;
    quote: string;
    challenges: TechniqueCoachChallenge[];
}

export interface TechniqueDetail {
    card: TechniqueCard;
    body: string;
    skillIconicNames: string[];
    dialogTurns: TechniqueDialogTurn[];
    case: TechniqueCase | null;
    coach: TechniqueCoach | null;
}

export interface TechniqueSkillFacet {
    iconicName: string;
    title: string;
    techniqueCount: number;
}

export interface TechniqueMeta {
    skills: TechniqueSkillFacet[];
    totalCount: number;
    userCounts: {
        mastered: number;
        master: number;
        unseen: number;
    };
}

function useGuidebookScope() {
    const user = useAuthStore((state) => state.authenticatedUser);
    return { userId: user?.id, organizationId: user?.orgId };
}

export function useTechniques(params: {
    skill?: string;
    search?: string;
    tags?: string[];
}) {
    const scope = useGuidebookScope();
    const { skill, search, tags } = params;
    const normalisedTags = (tags ?? []).filter(Boolean);
    return useQuery({
        queryKey: ["techniques", scope, skill ?? "", search ?? "", normalisedTags],
        queryFn: () => {
            const query = new URLSearchParams();
            if (skill) query.set("skill", skill);
            if (search) query.set("search", search);
            for (const tagValue of normalisedTags) {
                query.append("tag", tagValue);
            }
            const tail = query.toString();
            return apiClient.get<TechniqueCard[]>(
                `/techniques${tail ? `?${tail}` : ""}`
            );
        },
    });
}

export function useTechniquesMeta() {
    const scope = useGuidebookScope();
    return useQuery({
        queryKey: ["techniques-meta", scope],
        queryFn: () => apiClient.get<TechniqueMeta>("/techniques/meta"),
    });
}

export function useTechnique(slug: string | null) {
    const scope = useGuidebookScope();
    return useQuery({
        queryKey: ["technique", scope, slug],
        enabled: !!slug,
        queryFn: () =>
            apiClient.get<TechniqueDetail>(`/techniques/${encodeURIComponent(slug!)}`),
    });
}

export function useMarkTechniqueSeen() {
    const queryClient = useQueryClient();
    const scope = useGuidebookScope();
    const copy = useGuidebookCopy();
    return useMutation({
        mutationFn: (slug: string) =>
            apiClient.post<void>(`/techniques/${encodeURIComponent(slug)}/seen`, {}),
        onSuccess: (_result, slug) => {
            queryClient.setQueryData<TechniqueDetail>(["technique", scope, slug], (previous) => previous && ({
                ...previous, card: { ...previous.card, isNew: false },
            }));
            queryClient.invalidateQueries({ queryKey: ["techniques", scope] });
            queryClient.invalidateQueries({ queryKey: ["techniques-meta", scope] });
        },
        onError: () => {
            toast.error(copy.seenError);
        },
    });
}
