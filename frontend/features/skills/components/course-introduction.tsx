"use client";

import Link from "next/link";
import { useEffect, useRef, type ReactNode } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { courseName } from "../constants/course";
import { pathCopy } from "../constants/path-copy";
import { apiClient } from "@/shared/api/api-client";
import { CoverArtwork } from "./skill-cover";
import { ErrorState } from "@/shared/components/error-state";
import { Icon } from "@/shared/components/icon";
import { useAuthStore } from "@/shared/stores/auth-store";

const introduction = {
    size: "4 блока по 5 уроков",
    format: "Как проходит урок",
    explanation: "Сначала разберёшь приём и увидишь его в разговоре. Затем решишь несколько задач и ответишь клиенту голосом или текстом. В конце получишь разбор своей реплики.",
    goals: "Чему ты научишься",
    outcomes: [
        "Вести разговор по телефону и уточнять, что клиент имел в виду.",
        "Выяснять, как клиент решает задачу сейчас и что для него важнее всего.",
        "Подбирать решение и объяснять его пользу и цену на примере клиента.",
        "Договариваться о следующем шаге, фиксировать сроки и возвращаться с обещанным.",
    ],
    start: "Начать первый урок", back: "Назад", loadError: "Не удалось загрузить введение",
    saveError: "Не удалось сохранить выбор. Нажми кнопку ещё раз.", saving: "Открываем урок…",
};

export function CourseIntroduction({ lessonId, exitHref, firstLesson, children }: {
    lessonId: string; exitHref: string; firstLesson: boolean; children: ReactNode;
}) {
    const copy = introduction;
    const path = pathCopy;
    const user = useAuthStore(state => state.authenticatedUser);
    const client = useQueryClient();
    const prefix = ["course-introduction", user?.orgId, user?.id];
    const url = `/lessons/${lessonId}/introduction`;
    const status = useQuery({
        queryKey: [...prefix, lessonId], queryFn: () => apiClient.get<boolean>(url), staleTime: Infinity,
    });
    const start = useMutation({
        mutationFn: () => apiClient.put<void>(url, {}),
        onSuccess: () => client.setQueriesData({ queryKey: prefix }, false),
    });
    const heading = useRef<HTMLHeadingElement>(null);
    const player = useRef<HTMLDivElement>(null);
    useEffect(() => {
        if (status.data) heading.current?.focus();
        if (start.isSuccess) player.current?.focus({ preventScroll: true });
    }, [status.data, start.isSuccess]);

    if (status.data === false) return <div ref={player} tabIndex={-1} className="outline-none">{children}</div>;

    return <main lang="ru" className="min-h-(--screen-height) bg-path-canvas px-4 py-5 text-ink sm:px-6 sm:py-9">
        <div className="mx-auto max-w-2xl">
            <Link href={exitHref} className="mb-4 inline-flex min-h-11 items-center gap-2 rounded-lg text-sm font-semibold text-ink-2 focus-visible:outline-2 focus-visible:outline-primary">
                <Icon name="arrow-left" size={16} />{copy.back}
            </Link>
            {status.isLoadingError ? <ErrorState title={copy.loadError} message={path.retryHint} retryLabel={path.retry} onRetry={() => status.refetch()} />
                : status.data === undefined ? <p role="status">{path.loading}</p>
                : <article className="overflow-hidden rounded-3xl border border-line bg-surface">
                    <header className="relative isolate overflow-hidden bg-path-forest px-5 py-7 text-white sm:px-9 sm:py-9">
                        <CoverArtwork blockNumber={1} className="w-2/5 opacity-65" />
                        <p className="mb-3 text-sm font-semibold">{copy.size}</p>
                        <h1 ref={heading} tabIndex={-1} className="relative text-3xl font-bold tracking-tight outline-none sm:text-4xl">{courseName}</h1>
                    </header>
                    <div className="space-y-5 px-5 py-6 sm:px-9 sm:py-7">
                        <section>
                            <h2 className="mb-2 text-xl font-bold text-ink-heading">{copy.format}</h2>
                            <p className="leading-relaxed text-ink-2">{copy.explanation}</p>
                        </section>
                        <section>
                            <h2 className="mb-2 text-xl font-bold text-ink-heading">{copy.goals}</h2>
                            <ol className="ms-5 list-decimal space-y-1.5 leading-relaxed text-ink-2 marker:font-bold">
                                {copy.outcomes.map(outcome => <li key={outcome} className="ps-1">{outcome}</li>)}
                            </ol>
                        </section>
                        {start.isError && <p role="alert" className="text-sm text-ink">{copy.saveError}</p>}
                        <button type="button" disabled={start.isPending} onClick={() => start.mutate()}
                            className="inline-flex min-h-11 items-center justify-center gap-2 rounded-xl bg-primary px-5 py-3 font-semibold text-on-primary hover:bg-primary-strong focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ink disabled:opacity-65">
                            {start.isPending ? copy.saving : firstLesson ? copy.start : path.start}<Icon name="arrow-right" size={16} />
                        </button>
                    </div>
                </article>}
        </div>
    </main>;
}
