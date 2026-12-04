"use client";

import { useEffect, useRef, useState } from "react";
import { Icon } from "@/shared/components/icon";
import { GeoAvatar } from "@/shared/components/geo-avatar";
import { Button } from "@/shared/components/button";
import { useUserSearch } from "../hooks/use-friends";
import { useFriendCopy } from "../hooks/use-friend-copy";
import { FriendshipButton } from "./friendship-button";

export function FriendSearchBar({ onChatClick }: { onChatClick: (friendId: string) => void }) {
    const t = useFriendCopy();
    const [input, setInput] = useState("");
    const [open, setOpen] = useState(false);
    const container = useRef<HTMLDivElement>(null);
    const searchInput = useRef<HTMLInputElement>(null);
    const query = input.trim();
    const search = useUserSearch(query);
    const show = open && query.replace(/^@/, "").length >= 2;

    useEffect(() => {
        if (!show) return;

        function dismissOutside(event: Event) {
            if (event.target instanceof Node && !container.current?.contains(event.target)) setOpen(false);
        }

        document.addEventListener("pointerdown", dismissOutside, true);
        document.addEventListener("focusin", dismissOutside, true);
        return () => {
            document.removeEventListener("pointerdown", dismissOutside, true);
            document.removeEventListener("focusin", dismissOutside, true);
        };
    }, [show]);

    return (
        <div ref={container} className="relative" onKeyDown={event => {
            if (event.key === "Escape" && show) {
                event.preventDefault();
                searchInput.current?.focus();
                setOpen(false);
            }
        }}>
            <span className="frd-search-ic"><Icon name="search" size={16} /></span>
            <input ref={searchInput} type="search" value={input} onChange={event => { setInput(event.target.value); setOpen(true); }}
                onFocus={() => setOpen(true)} onClick={() => setOpen(true)} autoComplete="off" autoCapitalize="none" spellCheck={false}
                placeholder={t.search} aria-label={t.search} className="frd-search" />
            {show && <div className="frd-search-results">
                {search.isPending ? <p role="status" className="frd-search-empty">{t.loading}</p>
                    : search.isLoadingError ? <p role="alert" className="frd-search-empty">{t.searchError}{" "}
                        <button className="underline" onClick={() => search.refetch()}>{t.retry}</button></p>
                    : search.data?.length ? search.data.map(person => (
                        <div key={person.userId} className="frd-search-row">
                            <GeoAvatar seed={person.userId} size={36} />
                            <div className="min-w-0 flex-1">
                                <p className="truncate text-sm font-bold">{person.displayName}</p>
                                {person.nickname && <p className="truncate text-xs text-ink-3">@{person.nickname}</p>}
                            </div>
                            {person.friendshipStatus === "friends" ?
                                <Button size="sm" onClick={() => { setOpen(false); onChatClick(person.userId); }}>{t.message}</Button> :
                                person.friendshipStatus === "pending_outgoing" ? <span role="status" className="text-xs font-semibold text-ink-3">{t.pending}</span> :
                                <FriendshipButton userId={person.userId} nickname={query.startsWith("@") ? query : undefined} friendshipStatus={person.friendshipStatus} friendshipId={person.friendshipId ?? undefined} />}
                        </div>
                    )) : <p role="status" className="frd-search-empty">{t.noResults}</p>}
            </div>}
        </div>
    );
}
