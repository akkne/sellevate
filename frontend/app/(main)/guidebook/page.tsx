"use client";

import { Suspense, useDeferredValue, useRef, useState, type Ref } from "react";
import { useSearchParams } from "next/navigation";
import { MasteryRing, TechniqueBadges } from "@/features/skills/components/technique-indicators";
import { TechniqueReader } from "@/features/skills/components/technique-reader";
import { useGuidebookCopy, type GuidebookCopy } from "@/features/skills/constants/guidebook-copy";
import { useTechniques, useTechniquesMeta, type TechniqueCard } from "@/features/skills/hooks/use-techniques";
import { ErrorState } from "@/shared/components/error-state";
import { Icon } from "@/shared/components/icon";
import { Skeleton } from "@/shared/components/skeleton";

type Filter = { kind: "all" | "team" } | { kind: "skill"; skill: string };

export default function GuidebookPage() {
    return <Suspense><Guidebook /></Suspense>;
}

function Guidebook() {
    const copy = useGuidebookCopy();
    const requestedSlug = useSearchParams()?.get("technique");
    const [search, setSearch] = useState("");
    const [filter, setFilter] = useState<Filter>({ kind: "all" });
    const [tags, setTags] = useState<string[]>([]);
    const [openedSlug, setOpenedSlug] = useState<string | null>(null);
    const selectedSlug = openedSlug ?? requestedSlug;
    const opener = useRef<HTMLButtonElement>(null);
    const query = useDeferredValue(search.trim());
    const meta = useTechniquesMeta();
    const list = useTechniques({ skill: filter.kind === "skill" ? filter.skill : undefined, search: query || undefined, tags });
    const allMatches = list.data ?? [];
    const cards = filter.kind === "team" ? allMatches.filter((card) => card.teamSource != null) : allMatches;
    const selected = cards.find((card) => card.slug === selectedSlug);
    const filtered = Boolean(query || tags.length || filter.kind !== "all");
    const count = filtered ? list.data && cards.length : meta.data?.totalCount ?? list.data?.length;
    const mastered = filtered ? list.data && cards.filter((card) => card.masteryLevel >= 2).length : meta.data?.userCounts.mastered;

    function setSelectedSlug(slug: string | null) {
        setOpenedSlug(slug);
        if (requestedSlug) {
            const url = new URL(window.location.href);
            url.searchParams.delete("technique");
            window.history.replaceState(null, "", url);
        }
    }

    function selectFilter(next: Filter) {
        setFilter(next);
        setSelectedSlug(null);
    }

    function toggleTag(tag: string) {
        setTags((current) => current.includes(tag) ? current.filter((value) => value !== tag) : [...current, tag]);
        setSelectedSlug(null);
    }

    return (
        <div className={`page ref-page flex overflow-hidden${selected ? " has-panel" : ""}`}>
            <div className="ref-content">
                <header className="ref-header">
                    <h1 className="ref-title">{copy.title}</h1>
                    <p className="ref-subtitle" role="status">{copy.count(count)} · {copy.mastered} {mastered ?? "—"}</p>
                    <div className="ref-tools">
                        <label className="ref-search-wrap">
                            <span className="ref-search-ic" aria-hidden="true"><Icon name="search" size="sm" /></span>
                            <input type="search" className="ref-search" value={search} aria-label={copy.search} placeholder={copy.placeholder}
                                onChange={(event) => { setSearch(event.target.value); setSelectedSlug(null); }} />
                        </label>
                        <div className="ref-tags" role="group" aria-label={copy.skills}>
                            <button className={`ref-tag${filter.kind === "all" ? " active" : ""}`} aria-pressed={filter.kind === "all"}
                                onClick={() => selectFilter({ kind: "all" })}>{copy.all}</button>
                            {meta.data?.skills.map((item) => {
                                const active = filter.kind === "skill" && filter.skill === item.iconicName;
                                return (
                                    <button key={item.iconicName} className={`ref-tag${active ? " active" : ""}`} aria-pressed={active}
                                        onClick={() => selectFilter({ kind: "skill", skill: item.iconicName })}>
                                        {item.title}<span className="ml-1 opacity-50">{item.techniqueCount}</span>
                                    </button>
                                );
                            })}
                            {(filter.kind === "team" || allMatches.some((card) => card.teamSource != null)) && (
                                <button className={`ref-tag${filter.kind === "team" ? " active" : ""}`} aria-pressed={filter.kind === "team"}
                                    onClick={() => selectFilter({ kind: "team" })}>{copy.team}</button>
                            )}
                            {meta.isError && <button className="ref-tag" onClick={() => meta.refetch()}>{copy.skillError}. {copy.retry}</button>}
                        </div>
                        {tags.length > 0 && (
                            <div className="ref-active-tags" role="group" aria-label={copy.tags}>
                                {tags.map((tag) => (
                                    <button className="ref-active-tag" key={tag} aria-label={`${copy.removeTag} ${tag}`} onClick={() => toggleTag(tag)}>
                                        #{tag}<Icon name="close" size="xs" />
                                    </button>
                                ))}
                                <button className="ref-clear-tags" onClick={() => setTags([])}>{copy.clearTags}</button>
                            </div>
                        )}
                    </div>
                </header>
                <div className="ref-main-scroll">
                    {list.isError && <ErrorState compact title={copy.error} message={copy.retryHint} retryLabel={copy.retry} onRetry={() => list.refetch()} />}
                    {list.isPending ? (
                        <div className="ref-grid" role="status" aria-label={copy.loading}>
                            {[1, 2, 3, 4, 5, 6].map((item) => <Skeleton key={item} height={160} rounded={15} />)}
                        </div>
                    ) : list.data && !cards.length ? (
                        <div className="ref-empty">
                            <Icon name="search" size="lg" />
                            <h2 className="text-sm font-semibold text-ink-3">{filtered ? copy.noResults : copy.empty}</h2>
                            <span>{filtered ? copy.filterHint : copy.emptyHint}</span>
                        </div>
                    ) : (
                        <div className="ref-grid">
                            {cards.map((card) => <GuidebookCard key={card.id} card={card} copy={copy} tags={tags}
                                selected={selected?.slug === card.slug} onTag={toggleTag}
                                buttonRef={selected?.slug === card.slug ? opener : undefined}
                                onOpen={() => setSelectedSlug(selected?.slug === card.slug ? null : card.slug)} />)}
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

function GuidebookCard({ card, copy, tags, selected, buttonRef, onOpen, onTag }: {
    card: TechniqueCard; copy: GuidebookCopy; tags: string[]; selected: boolean; buttonRef?: Ref<HTMLButtonElement>; onOpen: () => void; onTag: (tag: string) => void;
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
                        ref={buttonRef} onClick={onOpen}>{card.name}</button>
                </h2>
                <p className="ref-card-desc">{card.summary}</p>
                {card.tags.length > 0 && <div className="ref-card-hashtags">
                    {card.tags.slice(0, 3).map((tag) => (
                        <button key={tag} className={`chip relative z-1 text-[11px]${tags.includes(tag) ? " primary" : ""}`}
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
