"use client";

import { PERSONA_LABELS } from "@/features/profile/constants/persona-labels";
import { useFriendCopy } from "../hooks/use-friend-copy";
import Link from "next/link";
import { Icon } from "@/shared/components/icon";
import { GeoAvatar } from "@/shared/components/geo-avatar";
import type { Friend } from "@/features/friends/hooks/use-friends";


interface FriendCardProps {
    friend: Friend;
    onChatClick: (friendUserId: string) => void;
}

export function FriendCard({ friend, onChatClick }: FriendCardProps) {
    const t = useFriendCopy();
    // Online presence is not tracked by the backend — omit the live dot
    // (the status dot slot is reserved for when presence is available).
    const focusLine = friend.persona
        ? (PERSONA_LABELS[friend.persona] ?? friend.persona)
        : null;

    return (
        <div className="frd-card">
            {/* Top row: avatar + message button */}
            <div className="frd-card-top">
                <div className="frd-card-avatar-wrap">
                    <Link href={`/friends/${friend.userId}`} aria-label={friend.displayName}>
                        <GeoAvatar seed={friend.displayName} size={44} />
                    </Link>
                    {/* Status dot — omitted (no presence data); add .online/.offline when available */}
                </div>
                <button
                    className="inline-flex min-h-9 items-center gap-1.5 rounded-lg border border-line px-2.5 text-xs font-semibold text-primary-ink hover:bg-surface-2"
                    onClick={() => onChatClick(friend.userId)}
                    aria-label={`${t.message} ${friend.displayName}`}
                >
                    <Icon name="message" size={16} />{t.message}
                </button>
            </div>

            {/* Name + focus line */}
            <Link
                href={`/friends/${friend.userId}`}
                style={{ textDecoration: "none", color: "inherit" }}
            >
                <p className="frd-card-name">{friend.displayName}</p>
                {focusLine && <p className="frd-card-sub">{focusLine}</p>}
            </Link>
        </div>
    );
}
