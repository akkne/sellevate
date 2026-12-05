"use client";

import { useFriendCopy } from "../hooks/use-friend-copy";
import { QueryLink } from "@/shared/components/query-link";
import { GeoAvatar } from "@/shared/components/geo-avatar";
import {
    useAcceptFriendRequest,
    useDeclineFriendRequest,
    useCancelFriendRequest,
    type FriendRequest,
} from "@/features/friends/hooks/use-friends";

const PERSONA_LABELS: Record<string, string> = {
    sdr: "SDR",
    account_executive: "Account Executive",
    account_manager: "Account Manager",
    founder: "Основатель",
    other: "Другое",
};

interface FriendRequestCardProps {
    request: FriendRequest;
    profileHref?: string;
}

export function FriendRequestCard({ request, profileHref = `/friends/${request.userId}` }: FriendRequestCardProps) {
    const t = useFriendCopy();
    const acceptMutation = useAcceptFriendRequest();
    const declineMutation = useDeclineFriendRequest();
    const cancelMutation = useCancelFriendRequest();

    const isIncoming = request.direction === "incoming";

    const subLabel = isIncoming
        ? (PERSONA_LABELS[request.persona ?? ""] ?? request.persona ?? t.wants)
        : t.pending;

    return (
        <div className="frd-req-card">
            {/* Gradient avatar */}
            <QueryLink
                href={profileHref}
                style={{ flexShrink: 0 }}
                aria-label={request.displayName}
            >
                <GeoAvatar seed={request.displayName} size={44} />
            </QueryLink>

            {/* Name + sub label */}
            <div className="frd-req-meta">
                <QueryLink
                    href={profileHref}
                    style={{ textDecoration: "none", color: "inherit" }}
                >
                    <p className="frd-req-name">{request.displayName}</p>
                </QueryLink>
                <p className="frd-req-sub">{subLabel}</p>
            </div>

            {/* Actions */}
            <div className="frd-req-actions">
                {isIncoming ? (
                    <>
                        <button
                            className="frd-req-accept"
                            disabled={acceptMutation.isPending}
                            onClick={() => acceptMutation.mutate(request.friendshipId)}
                            aria-label={t.accept}
                        >
                            {acceptMutation.isPending ? "…" : t.accept}
                        </button>
                        <button
                            className="frd-req-decline"
                            disabled={declineMutation.isPending}
                            onClick={() => declineMutation.mutate(request.friendshipId)}
                            aria-label={t.decline}
                        >
                            {declineMutation.isPending ? "…" : t.decline}
                        </button>
                    </>
                ) : (
                    <>
                        <span className="frd-req-pending-chip">{t.pending}</span>
                        <button
                            className="frd-req-decline"
                            disabled={cancelMutation.isPending}
                            onClick={() => cancelMutation.mutate(request.friendshipId)}
                            aria-label={t.cancelRequest}
                        >
                            {cancelMutation.isPending ? "…" : t.cancel}
                        </button>
                    </>
                )}
            </div>
        </div>
    );
}
