"use client";

import { useQuery } from "@tanstack/react-query";
import { ApiError, apiClient } from "@/shared/api/api-client";
import type {
    AssignmentCompletionRule,
    AssignmentContentKind,
    AssignmentProgressStatus,
} from "@/features/assignments/utils/completion-rule";

export {
    describeCompletionRule,
    daysUntilDeadline,
} from "@/features/assignments/utils/completion-rule";
export type {
    AssignmentCompletionRule,
    AssignmentContentKind,
    AssignmentProgressStatus,
} from "@/features/assignments/utils/completion-rule";

export interface ActiveAssignmentItem {
    kind: AssignmentContentKind;
    reference: string;
    orderIndex: number;
    /** Null when the referenced content was archived after the assignment was issued. */
    title: string | null;
    /** Set only for `lesson_version` — what `/session/:lessonId` needs. */
    lessonId: string | null;
}

export interface ActiveAssignment {
    id: string;
    title: string;
    goal: string | null;
    opensAt: string | null;
    deadline: string | null;
    completionRule: AssignmentCompletionRule;
    content: ActiveAssignmentItem[];
    status: AssignmentProgressStatus;
    bestScore: number | null;
    attemptCount: number;
    firstOpenedAt: string | null;
    completedAt: string | null;
}

interface MyAssignmentSummary {
    title: string;
    goal: string | null;
    assignmentStatus: "active" | "closed";
    progressStatus: AssignmentProgressStatus;
    opensAt: string | null;
    attemptCount: number;
    bestScore: number | null;
}

export function useMyAssignmentSummary(id: string) {
    return useQuery({
        queryKey: ["assignments", "summary", id],
        queryFn: async () => {
            try {
                return await apiClient.get<MyAssignmentSummary>(`/assignments/${encodeURIComponent(id)}/summary`);
            } catch (error) {
                if (error instanceof ApiError && error.status === 404) return null;
                throw error;
            }
        },
    });
}

/**
 * Phase 40.23. The caller's own unfinished assignments, soonest deadline first.
 *
 * An empty array is the normal case and the card renders nothing for it: the learning path is the
 * home screen, and an assignment strip is an addition to it rather than a replacement.
 */
export function useActiveAssignments() {
    return useQuery<ActiveAssignment[]>({
        queryKey: ["assignments", "active"],
        queryFn: () => apiClient.get<ActiveAssignment[]>("/assignments/active"),
        refetchOnMount: "always",
        refetchOnWindowFocus: "always",
    });
}
