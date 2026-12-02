"use client";

import { useEffect, useRef } from "react";
import Link from "next/link";
import ReactMarkdown from "react-markdown";
import { MasteryRing, TechniqueBadges } from "@/features/skills/components/technique-indicators";
import type { GuidebookCopy } from "@/features/skills/constants/guidebook-copy";
import { useMarkTechniqueSeen, useTechnique, type TechniqueCard, type TechniqueDetail } from "@/features/skills/hooks/use-techniques";
import { ErrorState } from "@/shared/components/error-state";
import { Icon } from "@/shared/components/icon";
import { Skeleton } from "@/shared/components/skeleton";

function ArticleBody({ text }: { text: string }) {
    const markdown = text.replace(/\\r\\n|\\[rn]/g, "\n").replace(/\\t/g, "    ");
    return (
        <ReactMarkdown components={{
            p: ({ children }) => <p className="mb-2.5 whitespace-pre-line last:mb-0">{children}</p>,
            h1: ({ children }) => <h4 className="mt-4 mb-2 font-bold">{children}</h4>,
            h2: ({ children }) => <h4 className="mt-4 mb-2 font-bold">{children}</h4>,
            h3: ({ children }) => <h4 className="mt-4 mb-2 font-bold">{children}</h4>,
            ul: ({ children }) => <ul className="mb-2.5 list-disc pl-5">{children}</ul>,
            ol: ({ children }) => <ol className="mb-2.5 list-decimal pl-5">{children}</ol>,
            blockquote: ({ children }) => <blockquote className="my-3 border-l-2 border-primary pl-3">{children}</blockquote>,
            a: ({ children, href }) => <a className="text-primary-ink underline underline-offset-4" href={href}>{children}</a>,
        }}>{markdown}</ReactMarkdown>
    );
}

export function TechniqueReader({ card, copy, onClose }: { card: TechniqueCard; copy: GuidebookCopy; onClose: () => void }) {
    const dialog = useRef<HTMLDialogElement>(null);
    const marked = useRef(false);
    const detail = useTechnique(card.slug);
    const { mutate: markSeen } = useMarkTechniqueSeen();
    const current = detail.data?.card ?? card;

    useEffect(() => {
        const panel = dialog.current;
        if (!panel) return;
        const opener = document.activeElement;
        const narrow = window.matchMedia("(max-width: 900px)");
        function showPanel() {
            if (!panel) return;
            if (panel.open) panel.close();
            if (narrow.matches) panel.showModal();
            else panel.show();
        }
        showPanel();
        narrow.addEventListener("change", showPanel);
        return () => {
            narrow.removeEventListener("change", showPanel);
            const returnFocus = panel.contains(document.activeElement);
            panel.close();
            if (returnFocus && opener instanceof HTMLElement && opener.isConnected) opener.focus({ preventScroll: true });
        };
    }, []);

    useEffect(() => {
        if (detail.data && card.isNew && !marked.current) {
            marked.current = true;
            markSeen(card.slug);
        }
    }, [card.isNew, card.slug, detail.data, markSeen]);

    return (
        <dialog ref={dialog} className="ref-panel wrap-anywhere" aria-labelledby="guide-reader-title"
            onCancel={(event) => { event.preventDefault(); onClose(); }}
            onKeyDown={(event) => {
                if (event.key === "Escape") { event.preventDefault(); onClose(); }
            }}
            onClick={(event) => {
                if (event.target === event.currentTarget && event.clientX < event.currentTarget.getBoundingClientRect().left) onClose();
            }}>
            <header className="ref-panel-head">
                <span className="ref-panel-eyebrow">{copy.technique}</span>
                <button className="ref-panel-close" onClick={onClose} aria-label={copy.close}><Icon name="close" size="sm" /></button>
            </header>
            <div className="ref-panel-scroll">
                <div className="ref-panel-pills">
                    <TechniqueBadges card={current} copy={copy} />
                    {current.primarySkillTitle && <span className="chip primary">{current.primarySkillTitle}</span>}
                </div>
                <h2 className="ref-panel-name" id="guide-reader-title">{current.name}</h2>
                {current.teamSource != null ? <p className="ref-card-skill">{current.teamSource}</p> : (
                    <div className="ref-panel-mastery">
                        <MasteryRing card={current} copy={copy} />
                        <div className="flex flex-col gap-0.5">
                            <span className="ref-panel-mastery-label">{copy.mastery}</span>
                            <span className="ref-panel-mastery-level">{current.masteryLevel > 0 ? `${copy.level} ${current.masteryLevel}` : copy.notStarted}</span>
                            <span className="ref-panel-mastery-pct">{current.masteryPercent}%</span>
                        </div>
                    </div>
                )}
                {current.tags.length > 0 && <div className="ref-panel-hashtags">
                    {current.tags.map((tag) => <span className="chip text-[11px]" key={tag}>#{tag}</span>)}
                </div>}
                {detail.isError && <ErrorState compact title={copy.detailError} message={copy.retryHint} retryLabel={copy.retry} onRetry={() => detail.refetch()} />}
                {detail.data ? <ArticleSections detail={detail.data} copy={copy} /> : detail.isPending && (
                    <div role="status" aria-label={copy.detailLoading} className="grid gap-3"><Skeleton height={24} /><Skeleton height={80} /></div>
                )}
            </div>
        </dialog>
    );
}

function ArticleSections({ detail, copy }: { detail: TechniqueDetail; copy: GuidebookCopy }) {
    const { card, coach } = detail;
    return (
        <>
            {detail.body && <section>
                <h3 className="ref-section-label">{copy.how}</h3>
                <div className="ref-body-text"><ArticleBody text={detail.body} /></div>
            </section>}

            {detail.dialogTurns.length > 0 && <section>
                <h3 className="ref-section-label">{copy.dialogue}</h3>
                <div className="ref-dlg-box">
                    {detail.dialogTurns.map((turn) => {
                        const side = turn.side === "me" ? "out" : "in";
                        return (
                            <div key={turn.orderIndex} className={`ref-bubble-wrap ${side}`}>
                                <span className="ref-bubble-speaker">{turn.side === "me" ? copy.seller : copy.customer}</span>
                                <p className={`ref-bubble ${side}`}>{turn.text}</p>
                                {turn.annotations.map((annotation, index) => <span key={index} className="ref-anno">↳ {annotation.label}</span>)}
                            </div>
                        );
                    })}
                </div>
            </section>}

            {detail.case && <section>
                <h3 className="ref-section-label">{copy.example}</h3>
                <div className="ref-case-text">
                    <h4 className="mb-1 font-bold text-ink-heading">{detail.case.title}</h4>
                    <ArticleBody text={detail.case.body} />
                </div>
                {detail.case.metrics && Object.keys(detail.case.metrics).length > 0 && <dl className="ref-metrics">
                    {Object.entries(detail.case.metrics).slice(0, 4).map(([label, value]) => <div key={label} className="ref-metric-tile">
                        <dt className="ref-metric-label order-2">{label}</dt><dd className="ref-metric-value">{String(value)}</dd>
                    </div>)}
                </dl>}
            </section>}

            {coach && <>
                <div className="ref-divider" />
                <section className="ref-coach">
                    <div className="ref-coach-identity">
                        <span className="ref-coach-avatar" aria-hidden="true">{coach.name.split(/\s+/).slice(0, 2).map((part) => part[0]?.toUpperCase()).join("")}</span>
                        <div><h3 className="ref-coach-name">{coach.name}</h3><p className="ref-coach-role">{coach.role}</p></div>
                    </div>
                    <blockquote className="ref-coach-quote">{coach.quote}</blockquote>
                    {coach.challenges.length > 0 && <ul className="grid gap-2">
                        {coach.challenges.map((challenge, index) => <li key={index} className="ref-coach-challenge">
                            <span aria-hidden="true" className="ref-coach-challenge-icon">→</span>{challenge.label}
                        </li>)}
                    </ul>}
                </section>
            </>}
            {card.teamSource == null && (card.primarySkillIconicName || coach) && (
                <Link className="ref-practice-btn" href={card.primarySkillIconicName ? `/skill/${encodeURIComponent(card.primarySkillIconicName)}` : "/dialog"}>
                    {copy.practice} →
                </Link>
            )}
        </>
    );
}
