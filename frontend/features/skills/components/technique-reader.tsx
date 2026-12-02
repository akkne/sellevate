"use client";

import { useEffect, useRef } from "react";
import Link from "next/link";
import ReactMarkdown from "react-markdown";
import { Icon } from "@/shared/components/icon";
import { ErrorState } from "@/shared/components/error-state";
import { Skeleton } from "@/shared/components/skeleton";
import type { GuidebookCopy } from "@/features/skills/constants/guidebook-copy";
import { useMarkTechniqueSeen, useTechnique, type TechniqueCard, type TechniqueDetail } from "@/features/skills/hooks/use-techniques";

function ArticleBody({ text }: { text: string }) {
    const markdown = text.replace(/\\r\\n|\\[rn]/g, "\n").replace(/\\t/g, "    ");
    return (
        <ReactMarkdown components={{
            p: ({ children }) => <p className="my-4 whitespace-pre-line">{children}</p>,
            h1: ({ children }) => <h3 className="mt-7 mb-2 text-xl font-bold text-ink-heading">{children}</h3>,
            h2: ({ children }) => <h3 className="mt-7 mb-2 text-xl font-bold text-ink-heading">{children}</h3>,
            h3: ({ children }) => <h3 className="mt-7 mb-2 text-xl font-bold text-ink-heading">{children}</h3>,
            ul: ({ children }) => <ul className="my-4 list-disc space-y-2 pl-6">{children}</ul>,
            ol: ({ children }) => <ol className="my-4 list-decimal space-y-2 pl-6">{children}</ol>,
            blockquote: ({ children }) => <blockquote className="my-4 border-l-2 border-primary pl-4">{children}</blockquote>,
            a: ({ children, href }) => <a className="text-primary-ink underline underline-offset-4" href={href}>{children}</a>,
        }}>{markdown}</ReactMarkdown>
    );
}

export function TechniqueReader({ card, copy, onClose }: { card: TechniqueCard; copy: GuidebookCopy; onClose: () => void }) {
    const dialog = useRef<HTMLDialogElement>(null);
    const marked = useRef(false);
    const detail = useTechnique(card.slug);
    const { mutate: markSeen } = useMarkTechniqueSeen();

    useEffect(() => {
        const element = dialog.current;
        const opener = document.activeElement;
        element?.showModal();
        return () => {
            element?.close();
            if (opener instanceof HTMLElement && opener.isConnected) opener.focus({ preventScroll: true });
        };
    }, []);

    useEffect(() => {
        if (detail.data && card.isNew && !marked.current) {
            marked.current = true;
            markSeen(card.slug);
        }
    }, [card.isNew, card.slug, detail.data, markSeen]);

    return (
        <dialog ref={dialog} aria-labelledby="guide-reader-title" onCancel={onClose}
            onClick={(event) => { if (event.target === dialog.current) onClose(); }}
            className="m-auto w-[min(780px,calc(100%-24px))] max-w-none overflow-visible rounded-2xl bg-surface p-0 text-ink shadow-2xl backdrop:bg-black/45 sm:w-[min(780px,calc(100%-64px))]">
            <div className="flex max-h-[90dvh] flex-col overflow-hidden rounded-2xl">
                <div className="flex shrink-0 items-center justify-between gap-3 border-b border-line px-5 py-2 sm:px-8">
                    <span className="flex min-w-0 items-center gap-2 text-sm font-semibold text-ink-3">
                        <Icon name={card.teamSource != null ? "users" : "book"} size="sm" className="shrink-0" />
                        <span className="wrap-anywhere">{card.teamSource != null ? copy.fromTeam : copy.title}</span>
                    </span>
                    <button onClick={onClose} aria-label={copy.close}
                        className="grid size-11 shrink-0 place-items-center rounded-full text-ink-secondary hover:bg-surface-3 focus-visible:outline-2 focus-visible:outline-primary-ink">
                        <Icon name="close" />
                    </button>
                </div>
                <div className="min-h-0 overflow-y-auto overscroll-contain px-5 pt-6 pb-8 wrap-anywhere sm:px-10 sm:pt-8 sm:pb-10">
                    {card.teamSource && <p className="mb-2 text-base font-semibold text-primary-ink">{card.teamSource}</p>}
                    <h2 id="guide-reader-title" className="max-w-[35ch] text-[26px] leading-tight font-extrabold tracking-tight text-balance text-ink-heading sm:text-[32px]">{card.name}</h2>
                    <p className="mt-3 text-[18px] leading-relaxed text-ink-secondary sm:text-[20px]">{card.summary}</p>

                    <div className="mt-4 flex flex-wrap items-center gap-x-3 gap-y-1 text-sm text-ink-3">
                        {card.teamSource == null && <span>{copy.difficulty[card.difficulty - 1] ?? card.difficultyName}</span>}
                        {card.masteryLevel > 0 && <span>{copy.mastery} · {copy.level} {card.masteryLevel} ({card.masteryPercent}%)</span>}
                        {card.tags.map((tag) => <span key={tag}>#{tag}</span>)}
                    </div>
                    {detail.isError && <ErrorState compact title={copy.detailError} message={copy.retryHint} retryLabel={copy.retry} onRetry={() => detail.refetch()} />}
                    {detail.data ? <ArticleSections detail={detail.data} copy={copy} /> : detail.isPending && (
                        <div role="status" aria-label={copy.detailLoading} className="mt-6 grid gap-3"><Skeleton height={22} /><Skeleton height={80} /></div>
                    )}
                </div>
            </div>
        </dialog>
    );
}

function ArticleSections({ detail, copy }: { detail: TechniqueDetail; copy: GuidebookCopy }) {
    const { card, coach } = detail;
    return (
        <div className="mt-5 border-t border-line pt-1 text-[17px] leading-[1.7] text-ink-2 sm:text-[18px]">
            {detail.body && <ArticleBody text={detail.body} />}

            {detail.dialogTurns.length > 0 && (
                <section className="mt-7">
                    <h3 className="mb-3 text-xl font-bold text-ink-heading">{copy.dialogue}</h3>
                    <ul className="space-y-3">
                        {detail.dialogTurns.map((turn, index) => <li key={index} className="rounded-xl bg-surface-3 px-4 py-3">
                            <p className="mb-1 text-sm font-semibold text-ink-secondary">{turn.side === "me" ? copy.seller : copy.customer}</p>
                            <p>{turn.text}</p>
                            {turn.annotations.map((annotation, i) => <p key={i} className="mt-1 text-sm text-primary-ink">{annotation.label}</p>)}
                        </li>)}
                    </ul>
                </section>
            )}

            {detail.case && (
                <section className="mt-7 rounded-r-xl border-l-[3px] border-primary bg-surface-2 px-4 py-4 sm:px-6">
                    <p className="mb-1 text-sm font-semibold text-primary-ink">{copy.example}</p>
                    <h3 className="text-xl leading-snug font-bold text-ink-heading">{detail.case.title}</h3>
                    <ArticleBody text={detail.case.body} />
                    {detail.case.metrics && <dl className="grid grid-cols-2 gap-3">
                        {Object.entries(detail.case.metrics).slice(0, 4).map(([label, value]) => <div key={label}>
                            <dt className="text-sm text-ink-3">{label}</dt><dd className="font-bold">{String(value)}</dd>
                        </div>)}
                    </dl>}
                </section>
            )}

            {coach && <section className="mt-7">
                <h3 className="text-xl font-bold text-ink-heading">{coach.name}</h3>
                <p className="text-sm text-ink-secondary">{coach.role}</p>
                <blockquote className="mt-3 border-l-2 border-line-strong pl-4">{coach.quote}</blockquote>
                {coach.challenges.length > 0 && <ul className="mt-3 list-disc space-y-1 pl-5">
                    {coach.challenges.map((challenge, index) => <li key={index}>{challenge.label}</li>)}
                </ul>}
            </section>}

            {card.teamSource == null && (card.primarySkillIconicName || coach) && (
                <Link className="btn btn-secondary mt-6 inline-flex min-h-11 items-center gap-2"
                    href={card.primarySkillIconicName ? `/skill/${encodeURIComponent(card.primarySkillIconicName)}` : "/dialog"}>
                    {copy.practice}<Icon name="chevron-right" size="sm" />
                </Link>
            )}
        </div>
    );
}
