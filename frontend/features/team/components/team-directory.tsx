import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useRouter } from "next/navigation";
import { apiClient } from "@/shared/api/api-client";
import { GeoAvatar } from "@/shared/components/geo-avatar";
import { Icon } from "@/shared/components/icon";
import type { ChatConversationSummary } from "@/features/friends/hooks/use-chat";
import { useTeamCopy } from "../hooks/use-team-copy";
import { TeamQueryState } from "./team-section";

interface Member { userId: string; displayName: string; isLeader: boolean }

export function TeamDirectory({ orgId, userId, isLeader }: { orgId: string; userId: string; isLeader: boolean }) {
    const t = useTeamCopy();
    const router = useRouter();
    const cache = useQueryClient();
    const roster = useQuery({
        queryKey: ["team-directory", orgId, userId],
        queryFn: () => apiClient.get<Member[]>("/memberships/team"),
    });
    const chat = useMutation({
        mutationFn: (colleagueId: string) => apiClient.post<ChatConversationSummary>("/chat/team-conversations", { colleagueId }),
        onSuccess: (conversation) => {
            void cache.invalidateQueries({ queryKey: ["chatConversations"] });
            router.push(`/friends?conv=${encodeURIComponent(conversation.conversationId)}`);
        },
    });
    const groups = isLeader
        ? [{ title: t.people, members: roster.data ?? [], empty: t.noColleagues }]
        : [
            { title: t.leaders, members: roster.data?.filter(person => person.isLeader) ?? [], empty: t.noLeader },
            { title: t.colleagues, members: roster.data?.filter(person => !person.isLeader && person.userId !== userId) ?? [], empty: t.noColleagues },
        ];

    return (
        <aside className="min-w-0 self-start rounded-2xl border border-line bg-surface p-5 sm:p-6">
            <h2 className="flex items-center gap-2 text-xl font-bold tracking-tight"><Icon name="team" size={21} />{t.directory}</h2>
            <TeamQueryState loading={roster.isPending} failed={roster.isError} retry={() => void roster.refetch()} />
            {roster.data && groups.map(group => (
                <section key={group.title} className="mt-6">
                    <h3 className="mb-1 flex items-center justify-between border-b border-line pb-2 text-sm font-semibold text-ink-3">
                        {group.title}<span className="tabular-nums">{group.members.length}</span>
                    </h3>
                    {group.members.length === 0 && <p className="mt-3 text-sm text-ink-3">{group.empty}</p>}
                    <ul className="divide-y divide-line">
                        {group.members.map(person => (
                            <li key={person.userId} className="flex flex-wrap items-center gap-x-3 gap-y-2 py-3">
                                <GeoAvatar seed={person.userId} size={36} />
                                <div className="min-w-0 flex-1">
                                    <p className="break-words font-bold">{person.displayName}</p>
                                    <p className="text-xs text-ink-3">{person.isLeader ? t.leader : t.employee}{person.userId === userId && ` · ${t.you}`}</p>
                                </div>
                                {person.userId !== userId && (isLeader || person.isLeader) && (
                                    <button type="button" onClick={() => chat.mutate(person.userId)} disabled={chat.isPending}
                                        aria-label={`${person.isLeader ? t.contactLeader : t.contact} · ${person.displayName}`}
                                        className="inline-flex min-h-10 cursor-pointer items-center gap-2 rounded-xl bg-primary-soft px-3 text-sm font-semibold text-primary-ink hover:brightness-95 disabled:opacity-60">
                                        <Icon name="message" size={16} />{chat.isPending && chat.variables === person.userId ? t.opening : t.contact}
                                    </button>
                                )}
                            </li>
                        ))}
                    </ul>
                </section>
            ))}
            {chat.isError && <p className="mt-3 text-sm text-bad" role="alert">{t.chatError}</p>}
        </aside>
    );
}
