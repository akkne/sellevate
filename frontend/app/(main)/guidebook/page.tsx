"use client";

import { useDeferredValue, useState } from "react";
import { ErrorState } from "@/shared/components/error-state";
import { Icon } from "@/shared/components/icon";
import { Skeleton } from "@/shared/components/skeleton";
import { TechniqueReader } from "@/features/skills/components/technique-reader";
import { useGuidebookCopy, type GuidebookCopy } from "@/features/skills/constants/guidebook-copy";
import { useTechniques, useTechniquesMeta, type TechniqueCard } from "@/features/skills/hooks/use-techniques";

type Section = { title: string; team: boolean; cards: TechniqueCard[] };

function groupTechniques(cards: TechniqueCard[], copy: GuidebookCopy) {
    const sections = new Map<string, Section>();
    for (const card of cards) {
        const team = card.teamSource != null;
        const title = team ? copy.team : card.tags[0] || card.primarySkillTitle || copy.library;
        const key = team ? "team" : `library-${title}`;
        const section = sections.get(key);
        if (section) section.cards.push(card);
        else sections.set(key, { title, team, cards: [card] });
    }
    return [...sections.values()];
}

export default function GuidebookPage() {
    const copy = useGuidebookCopy();
    const [search, setSearch] = useState("");
    const [skill, setSkill] = useState("");
    const [tags, setTags] = useState<string[]>([]);
    const [selectedSlug, setSelectedSlug] = useState<string | null>(null);
    const query = useDeferredValue(search.trim());
    const list = useTechniques({ skill, search: query, tags });
    const meta = useTechniquesMeta();
    const cards = list.data ?? [];
    const sections = groupTechniques(cards, copy);
    const selected = cards.find((card) => card.slug === selectedSlug);
    const filtered = Boolean(query || skill || tags.length);
    const mastered = filtered ? cards.filter((card) => card.masteryLevel >= 2).length : meta.data?.userCounts.mastered;

    function resetFilters() {
        setSearch("");
        setSkill("");
        setTags([]);
    }

    function toggleTag(tag: string) {
        setTags((current) => current.includes(tag) ? current.filter((value) => value !== tag) : [...current, tag]);
    }

    return (
        <div className="mx-auto w-full max-w-[1216px] px-5 pt-8 pb-14 sm:px-8 sm:pt-11 xl:px-12">
            <header>
                <h1 className="text-[30px] leading-tight font-extrabold tracking-tight text-ink-heading sm:text-[36px]">{copy.title}</h1>
                <p className="mt-2 max-w-[69ch] text-base leading-relaxed text-ink-secondary sm:text-[17px]">{copy.intro}</p>
            </header>

            <div className="mt-6 flex flex-wrap items-center gap-3">
                <label className="relative min-w-0 flex-[1_1_240px] sm:max-w-[480px]">
                    <Icon name="search" className="pointer-events-none absolute top-1/2 left-4 -translate-y-1/2 text-ink-3" />
                    <input type="search" aria-label={copy.search} placeholder={copy.search} value={search}
                        onChange={(event) => setSearch(event.target.value)}
                        className="h-12 w-full rounded-xl border border-line-strong bg-surface pr-4 pl-11 text-base text-ink placeholder:text-ink-3 focus-visible:outline-2 focus-visible:outline-primary-ink" />
                </label>
                {Boolean(meta.data?.skills.length) && (
                    <select aria-label={copy.skills} value={skill} onChange={(event) => setSkill(event.target.value)}
                        className="h-12 max-w-full rounded-xl border border-line-strong bg-surface px-3 text-base text-ink-2 focus-visible:outline-2 focus-visible:outline-primary-ink">
                        <option value="">{copy.allSkills}</option>
                        {meta.data?.skills.map((item) => <option key={item.iconicName} value={item.iconicName}>{item.title} ({item.techniqueCount})</option>)}
                    </select>
                )}
                {meta.isError && <button className="btn btn-ghost text-sm" onClick={() => meta.refetch()}>{copy.skillError}. {copy.retry}</button>}
            </div>

            {Boolean(tags.length) && (
                <div className="mt-3 flex flex-wrap gap-2" role="group" aria-label={copy.tags}>
                    {tags.map((tag) => <button key={tag} aria-label={`${copy.removeTag} ${tag}`} onClick={() => toggleTag(tag)}
                        className="flex items-center gap-2 rounded-lg bg-primary-soft px-3 py-2 text-sm text-primary-ink">{tag}<Icon name="close" size="xs" /></button>)}
                </div>
            )}

            <div className="mt-5 flex min-h-9 flex-wrap items-center justify-between gap-2 border-b border-line pb-3 text-sm text-ink-3">
                <p role="status">{filtered ? copy.found : copy.total} <b className="text-ink-2">{list.data ? cards.length : "—"}</b>
                    {mastered != null && <> <span aria-hidden="true" className="mx-2">·</span> {copy.mastered} <b className="text-ink-2">{mastered}</b></>}
                </p>
                {Boolean(search || skill || tags.length) && <button className="font-semibold text-primary-ink hover:underline" onClick={resetFilters}>{copy.clear}</button>}
            </div>
            {list.isError && <ErrorState compact title={copy.error} message={copy.retryHint} retryLabel={copy.retry} onRetry={() => list.refetch()} />}
            {list.isPending ? (
                <div role="status" aria-label={copy.loading} className="grid gap-3 py-7">
                    {[1, 2, 3].map((index) => <Skeleton key={index} height={94} />)}
                </div>
            ) : list.data && !cards.length ? (
                <div className="py-16 text-center">
                    <h2 className="text-xl font-bold text-ink">{filtered ? copy.noResults : copy.empty}</h2>
                    <p className="mt-2 text-ink-secondary">{filtered ? copy.filterHint : copy.emptyHint}</p>
                </div>
            ) : list.data ? (
                <div className="mt-7 grid items-start gap-8 lg:grid-cols-[185px_minmax(0,1fr)] xl:gap-12">
                    <nav aria-label={copy.contents} className="hidden lg:sticky lg:top-7 lg:block">
                        <h2 className="mb-3 text-base font-bold text-ink-heading">{copy.contents}</h2>
                        {sections.map((section, index) => <a key={index} href={`#guide-section-${index}`}
                            className="flex items-baseline justify-between gap-2 rounded-lg py-2.5 pr-2 text-[15px] leading-snug text-ink-secondary hover:text-primary-ink focus-visible:outline-primary-ink">
                            {section.title}<span className="text-sm text-ink-3">{section.cards.length}</span>
                        </a>)}
                    </nav>
                    <div className="min-w-0 space-y-9">
                        {sections.map((section, index) => (
                            <section key={`${section.team}-${section.title}`} id={`guide-section-${index}`} className="scroll-mt-6">
                                <h2 className="mb-3 flex items-center gap-2.5 text-xl leading-tight font-bold tracking-tight text-ink-heading sm:text-[23px]">
                                    <Icon name={section.team ? "users" : "book"} size="lg" className="shrink-0 text-primary-ink" />{section.title}
                                </h2>
                                <div className="divide-y divide-line overflow-hidden rounded-2xl border border-line bg-surface">
                                    {section.cards.map((card) => <ArticleRow key={card.id} card={card} copy={copy} section={section.title}
                                        tags={tags} onTag={toggleTag} onOpen={() => setSelectedSlug(card.slug)} />)}
                                </div>
                            </section>
                        ))}
                    </div>
                </div>
            ) : null}
            {selected && <TechniqueReader key={selected.slug} card={selected} copy={copy} onClose={() => setSelectedSlug(null)} />}
        </div>
    );
}

function ArticleRow({ card, copy, section, tags, onTag, onOpen }: {
    card: TechniqueCard; copy: GuidebookCopy; section: string; tags: string[]; onTag: (tag: string) => void; onOpen: () => void;
}) {
    return (
        <article className="group relative px-4 py-4 hover:bg-surface-2 sm:px-6 sm:py-5">
            <div className="flex items-start gap-3">
                <div className="min-w-0 flex-1">
                    <h3 className="text-[19px] leading-snug font-bold tracking-tight text-ink-heading sm:text-[21px]">
                        <button aria-haspopup="dialog" onClick={onOpen} className="text-left wrap-anywhere after:absolute after:inset-0 focus-visible:outline-2 focus-visible:outline-primary-ink">
                            {card.name}
                        </button>
                    </h3>
                    <p className="mt-1 max-w-[72ch] text-base leading-relaxed wrap-anywhere text-ink-secondary">{card.summary}</p>
                </div>
                <span aria-hidden="true" className="mt-0.5 grid size-8 shrink-0 place-items-center rounded-full bg-surface-3 text-ink-3 group-hover:bg-primary-soft group-hover:text-primary-ink">
                    <Icon name="chevron-right" size="sm" />
                </span>
            </div>
            <div className="mt-2 flex flex-wrap items-center gap-x-3 gap-y-1 text-sm text-ink-3">
                {card.teamSource && <span className="max-w-full wrap-anywhere">{card.teamSource}</span>}
                {card.tags.filter((tag) => tag !== section).slice(0, 3).map((tag) =>
                    <button className="relative z-1 rounded py-1 text-ink-3 hover:text-primary-ink hover:underline" key={tag}
                        onClick={() => onTag(tag)} aria-label={`${copy.filterTag} ${tag}`} aria-pressed={tags.includes(tag)}>#{tag}</button>)}
                {!card.isNew && <span className="inline-flex items-center gap-1"><Icon name="check" size="xs" />{card.masteryLevel > 0 ? `${copy.level} ${card.masteryLevel}` : copy.read}</span>}
            </div>
        </article>
    );
}
