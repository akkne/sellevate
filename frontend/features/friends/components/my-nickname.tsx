"use client";

import { useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { ApiError, apiClient } from "@/shared/api/api-client";
import { useProfile } from "@/features/profile/hooks/use-profile";
import { useFriendCopy } from "../hooks/use-friend-copy";

export function MyNickname() {
    const t = useFriendCopy();
    const profile = useProfile();
    const cache = useQueryClient();
    const [draft, setDraft] = useState<string | null>(null);
    const save = useMutation({
        mutationFn: (nickname: string) => apiClient.put<void>("/profile/nickname", { nickname }),
        onSuccess: async () => {
            await cache.invalidateQueries({ queryKey: ["profile"] });
            setDraft(null);
        },
    });
    if (!profile.data) return null;
    if (draft === null) return (
        <div className="flex flex-wrap items-baseline gap-2 text-sm text-ink-3">
            {profile.data.nickname && <span>{t.myNick} <strong className="text-ink">@{profile.data.nickname}</strong></span>}
            <button type="button" className="font-semibold text-primary-ink underline underline-offset-2"
                onClick={() => { save.reset(); setDraft(profile.data?.nickname ?? ""); }}>
                {profile.data.nickname ? t.edit : t.setNick}
            </button>
        </div>
    );
    return (
        <form className="max-w-md space-y-2" onSubmit={event => { event.preventDefault(); save.mutate(draft); }}>
            <label className="block text-sm font-semibold text-ink">{t.myNick}
                <input autoFocus required value={draft} onChange={event => { save.reset(); setDraft(event.target.value); }}
                    className="mt-1 block w-full rounded-lg border border-line bg-surface px-3 py-2" disabled={save.isPending}
                    aria-describedby="nickname-hint" pattern="@?[a-zA-Zа-яА-ЯёЁ0-9_]{2,32}" maxLength={33} autoCapitalize="none" spellCheck={false} />
            </label>
            <p id="nickname-hint" className="text-xs text-ink-3">{t.nickHint}</p>
            {save.isError && <p role="alert" className="text-sm text-bad">{save.error instanceof ApiError && save.error.status === 409
                ? t.taken : save.error instanceof ApiError && save.error.status === 400 ? t.invalid : t.saveError}</p>}
            <div className="flex gap-3 text-sm font-semibold">
                <button disabled={save.isPending} className="rounded-lg bg-primary px-3 py-2 text-on-primary">{t.save}</button>
                <button type="button" disabled={save.isPending} onClick={() => setDraft(null)}>{t.cancel}</button>
            </div>
        </form>
    );
}
