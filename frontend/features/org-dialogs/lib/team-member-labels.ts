import { UNNAMED_MEMBER_LABEL } from "@/features/org-dialogs/constants/dialog-review-dictionary";
import type { TeamMemberName } from "@/features/org-shell/hooks/use-team-directory";

/**
 * `AdminDialogSessionSummaryDto` includes `userId`. Use the skill map to resolve each name
 * and keep an id fragment for any team member missing from the map.
 */

const UNNAMED_IDENTIFIER_LENGTH = 8;

export function buildMemberNamesByUserId(memberNames: TeamMemberName[]): Map<string, string> {
    return new Map(memberNames.map((member) => [member.userId, member.displayName]));
}

export function resolveMemberLabel(
    userId: string,
    memberNamesByUserId: Map<string, string>
): string {
    const displayName = memberNamesByUserId.get(userId);
    if (displayName) return displayName;
    return `${UNNAMED_MEMBER_LABEL} · ${userId.slice(0, UNNAMED_IDENTIFIER_LENGTH)}`;
}

/**
 * The name a note thread shows for one side of it. A note's own DTO carries the display names
 * Learning resolved, so the directory is only a fallback here — and «Вы» wins over both,
 * because the point of the label is telling the two sides of the argument apart.
 */
export function resolveNoteParticipantLabel(
    userId: string,
    storedDisplayName: string | null,
    currentUserId: string | null,
    currentUserLabel: string,
    memberNamesByUserId: Map<string, string>
): string {
    if (currentUserId !== null && userId === currentUserId) return currentUserLabel;
    if (storedDisplayName) return storedDisplayName;
    return resolveMemberLabel(userId, memberNamesByUserId);
}
