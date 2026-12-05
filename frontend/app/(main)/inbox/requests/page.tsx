"use client";

import { QueryLink } from "@/shared/components/query-link";
import { useSearchParams } from "next/navigation";
import { Suspense } from "react";
import { FriendRequestCard } from "@/features/friends/components/friend-request-card";
import { useFriendCopy } from "@/features/friends/hooks/use-friend-copy";
import { useFriendRequests, useFriends, usePublicProfile } from "@/features/friends/hooks/use-friends";
import { ApiError } from "@/shared/api/api-client";
import { UserAvatar } from "@/shared/components/user-avatar";

function contactHref(userId: string) {
    return `/inbox/requests?contact=${encodeURIComponent(userId)}`;
}

export default function RequestsPage() {
    return <section className="mx-auto max-w-2xl space-y-4 p-5 md:p-8"><Suspense><RequestDestination /></Suspense></section>;
}

function RequestDestination() {
    const search = useSearchParams();
    const contact = search.get("contact");
    if (contact) return <Contact userId={contact} />;
    if (search.has("accepted")) return <AcceptedRequests />;
    return <IncomingRequests requestId={search.get("request")} />;
}

function IncomingRequests({ requestId }: { requestId: string | null }) {
    const t = useFriendCopy();
    const { data, isPending, isLoadingError, refetch } = useFriendRequests();
    const requests = data?.filter(row => row.direction === "incoming" && (!requestId || row.friendshipId === requestId));
    return <>
        <h1 className="screen-title">{t.requests}</h1>
        {isPending && <p role="status">{t.loading}</p>}
        {isLoadingError && <p role="alert">{t.requestsError} <button className="underline" onClick={() => refetch()}>{t.retry}</button></p>}
        {requests?.length === 0 && <p>{requestId ? t.requestNoLongerPending : t.noRequests}</p>}
        {requests?.map(row => <FriendRequestCard key={row.friendshipId} request={row} profileHref={contactHref(row.userId)} />)}
    </>;
}

function Contact({ userId }: { userId: string }) {
    const t = useFriendCopy();
    const { data: profile, isPending, error, refetch } = usePublicProfile(userId);
    if (isPending) return <p role="status">{t.loading}</p>;
    if (!profile) {
        if (error instanceof ApiError && error.status === 404) return <p>{t.contactUnavailable}</p>;
        return <p role="alert">{t.profileError} <button className="underline" onClick={() => refetch()}>{t.retry}</button></p>;
    }
    return <div className="flex items-center gap-4">
        <UserAvatar avatarUrl={profile.avatarUrl} seed={profile.displayName} size={56} />
        <div>
            <h1 className="screen-title">{profile.displayName}</h1>
            {profile.friendshipStatus === "friends" && <p className="text-sm text-ink-3">{t.isFriend}</p>}
        </div>
    </div>;
}

function AcceptedRequests() {
    const t = useFriendCopy();
    const { data, isPending, isLoadingError, refetch } = useFriends();
    return <>
        <h1 className="screen-title">{t.acceptedRequests}</h1>
        {isPending && <p role="status">{t.loading}</p>}
        {isLoadingError && <p role="alert">{t.friendsError} <button className="underline" onClick={() => refetch()}>{t.retry}</button></p>}
        {data?.length === 0 && <p>{t.noFriends}</p>}
        {data?.map(friend => <QueryLink key={friend.userId} className="block underline" href={contactHref(friend.userId)}>{friend.displayName}</QueryLink>)}
    </>;
}
