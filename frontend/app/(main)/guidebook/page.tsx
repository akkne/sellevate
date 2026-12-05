"use client";

import { Suspense, useDeferredValue, useRef, useState, type MouseEvent } from "react";
import { useSearchParams } from "next/navigation";
import { MasteryRing, TechniqueBadges } from "@/features/skills/components/technique-indicators";
import { TechniqueReader } from "@/features/skills/components/technique-reader";
import { useGuidebookCopy, type GuidebookCopy } from "@/features/skills/constants/guidebook-copy";
import { useRecommendTechnique, useTechniques, type TechniqueCard } from "@/features/skills/hooks/use-techniques";
import { ApiError } from "@/shared/api/api-client";
import { ErrorState } from "@/shared/components/error-state";
import { Icon } from "@/shared/components/icon";
import { Skeleton } from "@/shared/components/skeleton";

export default function GuidebookPage() {
    return <Suspense><Guidebook /></Suspense>;
}

function Guidebook() {
    const copy = useGuidebookCopy();
    const requestedSlug = useSearchParams()?.get("technique");
    const [search, setSearch] = useState("");
    const [teamOnly, setTeamOnly] = useState(false);
    const [tags, setTags] = useState<string[]>([]);
    const [openedSlug, setOpenedSlug] = useState<string | null>(null);
    const selectedSlug = openedSlug ?? requestedSlug;
    const opener = useRef<HTMLButtonElement>(null);
    const query = useDeferredValue(search.trim());
    const list = useTechniques({ search: query || undefined, tags });
    const suggestion = useRecommendTechnique();
    const recommended = suggestion.data?.technique;
    const allMatches = list.data ?? [];
    const cards = teamOnly ? allMatches.filter((card) => card.teamSource != null) : allMatches;
    const countedCards = recommended && !cards.some((card) => card.id === recommended.id) ? [...cards, recommended] : cards;
    const countsReady = list.data !== undefined || recommended != null;
    const selected = selectedSlug === recommended?.slug ? recommended : cards.find((card) => card.slug === selectedSlug);
    const filtered = Boolean(query || tags.length || teamOnly);
    const hasSuggestionState = !suggestion.isIdle;
    const limitReached = suggestion.error instanceof ApiError && suggestion.error.status === 429;

    function setSelectedSlug(slug: string | null) {
        setOpenedSlug(slug);
        if (requestedSlug) {
            const url = new URL(window.location.href);
            url.searchParams.delete("technique");
            window.history.replaceState(null, "", url);
        }
    }

    function resetSelection() {
        suggestion.reset();
        setSelectedSlug(null);
    }

    function toggleTag(tag: string) {
        setTags((current) => current.includes(tag) ? current.filter((value) => value !== tag) : [...current, tag]);
        resetSelection();
    }

    function openCard(event: MouseEvent<HTMLButtonElement>, card: TechniqueCard) {
        opener.current = event.currentTarget;
        setSelectedSlug(selected?.slug === card.slug ? null : card.slug);
    }

    function recommend() {
        const goal = search.trim();
        if (!goal || suggestion.isPending) return;
        setSelectedSlug(null);
        suggestion.mutate({ goal, language: copy.language, tags, teamOnly });
    }

    return (
        <div className={`page ref-page flex overflow-hidden${selected ? " has-panel" : ""}`}>
            <div className="ref-content">
                <header className="ref-header">
                    <h1 className="ref-title">{copy.title}</h1>
                    <p className="ref-subtitle" role="status">{copy.count(countsReady ? countedCards.length : undefined)} · {copy.mastered} {countsReady ? countedCards.filter((card) => card.masteryLevel >= 2).length : "—"}</p>
                    <div className="ref-tools">
                        <form className="flex max-w-2xl flex-wrap items-stretch gap-2" role="search"
                            onSubmit={(event) => { event.preventDefault(); recommend(); }}>
                            <label className="ref-search-wrap min-w-0 grow basis-64">
                                <span className="ref-search-ic" aria-hidden="true"><Icon name="search" size="sm" /></span>
                                <input type="search" className="ref-search h-full" value={search} maxLength={500}
                                    aria-label={copy.search} placeholder={copy.placeholder}
                                    onChange={(event) => { setSearch(event.target.value); resetSelection(); }} />
                            </label>
                            <button type="submit" className="btn btn-soft min-h-10" disabled={!search.trim() || suggestion.isPending}>
                                {copy.recommend}
                            </button>
                        </form>
                        {(teamOnly || allMatches.some((card) => card.teamSource != null)) && (
                            <button className={`ref-tag self-start${teamOnly ? " active" : ""}`} aria-pressed={teamOnly}
                                onClick={() => { setTeamOnly(!teamOnly); resetSelection(); }}>{copy.team}</button>
                        )}
                        {tags.length > 0 && (
                            <div className="ref-active-tags" role="group" aria-label={copy.tags}>
                                {tags.map((tag) => (
                                    <button className="ref-active-tag" key={tag} aria-label={`${copy.removeTag} ${tag}`} onClick={() => toggleTag(tag)}>
                                        #{tag}<Icon name="close" size="xs" />
                                    </button>
                                ))}
                                <button className="ref-clear-tags" onClick={() => { setTags([]); resetSelection(); }}>{copy.clearTags}</button>
                            </div>
                        )}
                    </div>
                </header>
                <div className="ref-results">
                    <div aria-live="polite">
                        {suggestion.isPending && <p className="mb-4 text-sm text-ink-3">{copy.recommending}</p>}
                        {suggestion.isError && <p className="mb-4 text-sm text-ink-3">
                            {limitReached ? copy.recommendationLimit : copy.recommendationError}
                        </p>}
                        {suggestion.isSuccess && (recommended ? (
                            <section aria-label={copy.recommended} className="mb-5 grid max-w-2xl gap-2 rounded-xl border border-line bg-surface p-4">
                                <span className="text-xs font-semibold text-primary-ink">{copy.recommended}</span>
                                <h2 className="font-bold text-ink-heading">{recommended.name}</h2>
                                <p className="text-sm text-ink-3">{suggestion.data.reason}</p>
                                <button className="btn btn-soft justify-self-start" aria-haspopup="dialog" aria-expanded={selected?.slug === recommended.slug}
                                    onClick={(event) => openCard(event, recommended)}>{copy.openTechnique}</button>
                            </section>
                        ) : <p className="mb-4 text-sm text-ink-3">{copy.noRecommendation}</p>)}
                    </div>
                    {list.isError && <ErrorState compact title={copy.error} message={copy.retryHint} retryLabel={copy.retry} onRetry={() => list.refetch()} />}
                    {list.isPending ? (
                        <div className="ref-grid" role="status" aria-label={copy.loading}>
                            {[1, 2, 3, 4, 5, 6].map((item) => <Skeleton key={item} height={160} rounded={15} />)}
                        </div>
                    ) : list.data && !cards.length ? (
                        !hasSuggestionState && <div className="ref-empty">
                            <Icon name="search" size="lg" />
                            <h2 className="text-sm font-semibold text-ink-3">{filtered ? copy.noResults : copy.empty}</h2>
                            <span>{filtered ? copy.filterHint : copy.emptyHint}</span>
                        </div>
                    ) : (
                        <div className="ref-grid">
                            {cards.map((card) => <GuidebookCard key={card.id} card={card} copy={copy} tags={tags}
                                selected={selected?.slug === card.slug} onTag={toggleTag}
                                onOpen={(event) => openCard(event, card)} />)}
                        </div>
                    )}
                </div>
            </div>
            {selected && <TechniqueReader key={selected.slug} card={selected} copy={copy} onClose={() => {
                setSelectedSlug(null);
                opener.current?.focus({ preventScroll: true });
            }} />}
        </div>
    );
}

function GuidebookCard({ card, copy, tags, selected, onOpen, onTag }: {
    card: TechniqueCard; copy: GuidebookCopy; tags: string[]; selected: boolean; onOpen: (event: MouseEvent<HTMLButtonElement>) => void; onTag: (tag: string) => void;
}) {
    return (
        <article className={`ref-card relative wrap-anywhere${selected ? " selected" : ""}`}>
            <div className="ref-card-inner">
                <div className="ref-card-badges">
                    <TechniqueBadges card={card} copy={copy} />
                    {card.teamSource == null && <MasteryRing card={card} compact copy={copy} />}
                </div>
                <h2 className="ref-card-name">
                    <button className="text-left after:absolute after:inset-0" aria-haspopup="dialog" aria-expanded={selected}
                        onClick={onOpen}><span className="line-clamp-2">{card.name}</span></button>
                </h2>
                <p className="ref-card-desc"><span className="line-clamp-3">{card.summary}</span></p>
                {card.tags.length > 0 && <div className="ref-card-hashtags">
                    {card.tags.slice(0, 3).map((tag) => (
                        <button key={tag} className={`chip relative z-1 max-w-full truncate text-[11px]${tags.includes(tag) ? " primary" : ""}`}
                            aria-pressed={tags.includes(tag)} aria-label={`${copy.filterTag} ${tag}`} onClick={() => onTag(tag)}>#{tag}</button>
                    ))}
                </div>}
            </div>
            <div className="ref-card-footer">
                <span className="ref-card-skill">{card.teamSource ?? card.primarySkillTitle ?? copy.technique}</span>
                <span className="ref-card-read shrink-0" aria-hidden="true">{copy.read} →</span>
            </div>
        </article>
    );
}
