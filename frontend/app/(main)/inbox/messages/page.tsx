"use client";

import { Suspense } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import { RailChatView } from "@/features/friends/components/chat-window";
import { ConversationCard } from "@/features/friends/components/conversation-card";
import { useConversations } from "@/features/friends/hooks/use-chat";
import { useFriendCopy } from "@/features/friends/hooks/use-friend-copy";

export default function MessagesPage() {
    return <Suspense><Messages /></Suspense>;
}

function Messages() {
    const search = useSearchParams();
    const conversation = search.get("conversation");
    const sender = search.get("sender");
    const router = useRouter();
    const t = useFriendCopy();
    const chats = useConversations();
    const matches = sender ? chats.data?.filter(chat => chat.friendDisplayName === sender) : undefined;
    const selected = conversation || (matches?.length === 1 ? matches[0].conversationId : null);

    if (selected) {
        return (
            <section aria-label={t.chat} className="frd-screen mx-auto max-w-3xl border-x border-line bg-surface" data-chat-open="true">
                <RailChatView key={selected} conversationId={selected} onBack={() => router.replace("/inbox/messages")} />
            </section>
        );
    }

    return (
        <section className="mx-auto max-w-3xl space-y-4 p-5 md:p-8">
            <h1 className="screen-title">{t.chats}</h1>
            {chats.isPending && <p role="status">{t.loading}</p>}
            {chats.isLoadingError && <p role="alert">{t.chatsError} <button className="underline" onClick={() => chats.refetch()}>{t.retry}</button></p>}
            {chats.data?.length === 0 && <p>{t.noChats}</p>}
            {(matches?.length ? matches : chats.data)?.map(chat => (
                <ConversationCard key={chat.conversationId} conversation={chat} isActive={false}
                    href={`/inbox/messages?conversation=${encodeURIComponent(chat.conversationId)}`} />
            ))}
        </section>
    );
}
