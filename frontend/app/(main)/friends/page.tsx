"use client";

import { Suspense } from "react";
import { useSearchParams } from "next/navigation";
import { useFriends, useFriendRequests } from "@/features/friends/hooks/use-friends";
import { useCreateConversation, useConversations } from "@/features/friends/hooks/use-chat";
import { useFriendCopy } from "@/features/friends/hooks/use-friend-copy";
import { FriendCard } from "@/features/friends/components/friend-card";
import { FriendRequestCard } from "@/features/friends/components/friend-request-card";
import { FriendActivityFeed } from "@/features/friends/components/friend-activity-feed";
import { FriendSearchBar } from "@/features/friends/components/user-search-bar";
import { MyNickname } from "@/features/friends/components/my-nickname";
import { RailChatView } from "@/features/friends/components/chat-window";
import { ConversationCard } from "@/features/friends/components/conversation-card";

export default function FriendsPage() {
    return <Suspense><FriendsPageContent /></Suspense>;
}

function FriendsPageContent() {
    const t = useFriendCopy();
    const selected = useSearchParams().get("conv");
    const friends = useFriends();
    const requests = useFriendRequests();
    const chats = useConversations();
    const create = useCreateConversation();

    function select(id: string) {
        const url = new URL(window.location.href);
        const switchingChat = url.searchParams.has("conv");
        url.searchParams.set("conv", id);
        if (switchingChat) {
            window.history.replaceState({ fromChatList: window.history.state?.fromChatList }, "", url);
        } else {
            window.history.pushState({ fromChatList: true }, "", url);
        }
    }

    function closeChat() {
        if (window.history.state?.fromChatList) {
            window.history.back();
            return;
        }
        const url = new URL(window.location.href);
        url.searchParams.delete("conv");
        window.history.replaceState(null, "", url);
    }
    function openChat(friendId: string) {
        const chat = chats.data?.find(row => row.friendUserId === friendId);
        if (chat) select(chat.conversationId);
        else create.mutate(friendId, { onSuccess: row => select(row.conversationId) });
    }
    function failure(label: string, retry: () => void) {
        return <p role="alert" className="my-3 text-sm text-bad">{label}{" "}
            <button className="font-semibold underline" onClick={retry}>{t.retry}</button></p>;
    }

    return (
        <div className="frd-screen" data-chat-open={Boolean(selected)}>
            <header className="frd-header">
                <div className="mb-4 flex flex-wrap items-start justify-between gap-2">
                    <h1 className="screen-title">{t.friends}</h1>
                    <MyNickname />
                </div>
                <div className="frd-search-wrap"><FriendSearchBar onChatClick={openChat} /></div>
            </header>
            <div className="frd-body">
                <div className="frd-main">
                    {requests.isLoadingError && failure(t.requestsError, () => requests.refetch())}
                    {(["incoming", "outgoing"] as const).map(direction => {
                        const items = requests.data?.filter(row => row.direction === direction);
                        return items?.length ? <section key={direction}>
                            <h2 className="frd-section-label">{direction === "incoming" ? t.requests : t.outgoing}</h2>
                            {items.map(row => <FriendRequestCard key={row.friendshipId} request={row} />)}
                        </section> : null;
                    })}
                    <h2 className="frd-section-label">{t.friends}</h2>
                    {friends.isPending ? <p role="status">{t.loading}</p> : friends.isLoadingError ?
                        failure(t.friendsError, () => friends.refetch()) : friends.data.length ? (
                            <div className="frd-grid">{friends.data.map(friend =>
                                <FriendCard key={friend.userId} friend={friend} onChatClick={openChat} />)}</div>
                        ) : <div className="frd-empty"><p className="frd-empty-title">{t.noFriends}</p>
                            <p className="frd-empty-sub">{t.findFirst}</p></div>}
                    <section className="mt-5 border-t border-line pt-3">
                        <h2 className="text-sm font-semibold text-ink-3">{t.activity}</h2>
                        <FriendActivityFeed />
                    </section>
                </div>
                <aside className="frd-rail" aria-label={t.chats}>
                    {selected ? <RailChatView key={selected} conversationId={selected} onBack={closeChat} /> :
                        <>
                            <h2 className="frd-rail-head font-bold">{t.chats}</h2>
                            <div className="min-h-0 space-y-2 overflow-y-auto p-4">
                                {chats.isPending ? <p role="status">{t.loading}</p> : chats.isLoadingError ?
                                    failure(t.chatsError, () => chats.refetch()) : chats.data.length ?
                                    chats.data.map(row => <ConversationCard key={row.conversationId} conversation={row} onSelect={select} />) :
                                    <p className="text-sm text-ink-3">{t.noChats}</p>}
                            </div>
                        </>}
                </aside>
            </div>
        </div>
    );
}
