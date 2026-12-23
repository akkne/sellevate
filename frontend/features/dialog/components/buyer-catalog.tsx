"use client";

import "@fontsource-variable/manrope";
import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { useEffect, useMemo, useRef, useState, useSyncExternalStore } from "react";
import { createPortal } from "react-dom";
import { Icon } from "@/shared/components/icon";
import { useBuyerLibrary } from "../hooks/use-buyer-library";
import { BuyerCard } from "./buyer-card";
import { browseLibrary, type Choice } from "./buyer-catalog-data";
import { BuyerDirectory, CatalogFilters } from "./buyer-directory";
import { LibraryDialog } from "./buyer-library";

const wideScreen = "(min-width: 64rem) and (min-height: 34rem)";
const pageSize = 12;
const initial = { query: "", group: "", selected: "", page: 0 };

function subscribeScreen(onChange: () => void) {
    const media = window.matchMedia(wideScreen);
    media.addEventListener("change", onChange);
    return () => media.removeEventListener("change", onChange);
}

function Presentation({ directory, change }: { directory: boolean; change: (directory: boolean) => void }) {
    return (
        <div role="group" aria-label="Вид библиотеки" className="flex items-center rounded-full bg-library-muted p-1">
            <button type="button" className="grid size-10 place-items-center rounded-full transition-colors aria-pressed:bg-library-selected aria-pressed:text-library-on-selected aria-[pressed=false]:hover:bg-surface"
                aria-pressed={directory} aria-label="Список с подробностями" title="Список с подробностями" onClick={() => change(true)}>
                <svg width="20" height="20" viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" aria-hidden="true">
                    <path d="M7 5h10M7 10h10M7 15h10M3 5h.2M3 10h.2M3 15h.2" />
                </svg>
            </button>
            <button type="button" className="grid size-10 place-items-center rounded-full transition-colors aria-pressed:bg-library-selected aria-pressed:text-library-on-selected aria-[pressed=false]:hover:bg-surface"
                aria-pressed={!directory} aria-label="Сетка карточек" title="Сетка карточек" onClick={() => change(false)}>
                <Icon name="grid" size="md" />
            </button>
        </div>
    );
}

function ViewLink({ scenarios, active, count }: { scenarios?: boolean; active: boolean; count: number }) {
    return (
        <Link href={scenarios ? "/dialog/library?view=scenarios" : "/dialog/library"} scroll={false} aria-current={active ? "page" : undefined}
            className={`inline-flex min-h-10 flex-1 items-center justify-center gap-1.5 rounded-full px-2 py-1.5 text-[12px] font-bold whitespace-nowrap transition-colors min-[380px]:gap-2 min-[380px]:px-2.5 min-[380px]:text-[13px] sm:flex-auto sm:px-4 ${active
                ? "bg-library-selected text-library-on-selected" : "hover:bg-surface"}`}>
            {scenarios ? "Сценарии" : "Психотипы"}{" "}
            {count > 0 && <span className={`shrink-0 rounded-full px-2 py-0.5 text-xs font-bold tabular-nums ${active ? "bg-primary text-on-primary" : "bg-surface text-ink-2"}`}>{count}</span>}
        </Link>
    );
}

function LibraryNotice({ loading, failed, available, retry }: { loading: boolean; failed: boolean; available: boolean; retry: () => void }) {
    if (loading) {
        return <div role="status" className="library-panel flex min-h-64 items-center justify-center gap-3 p-6 text-sm font-semibold">
            <span className="size-5 rounded-full border-2 border-line-strong border-t-ink motion-safe:animate-spin" aria-hidden="true" />
            Загружаем библиотеку…
        </div>;
    }
    return <div className={`library-panel flex flex-wrap items-center justify-center gap-4 p-5 text-sm ${available ? "" : "min-h-56 flex-col text-center"}`}>
        {failed
            ? <p role="alert">{available ? "Не удалось обновить библиотеку. Показаны сохранённые данные." : "Не удалось загрузить библиотеку переговоров."}</p>
            : <p role="status">В этом разделе пока нет карточек.</p>}
        <button className="library-action" type="button" onClick={retry}>{failed ? "Повторить" : "Обновить"}</button>
    </div>;
}

export function BuyerCatalog() {
    const byScenario = useSearchParams().get("view") === "scenarios";
    const { data, isLoading, isError, refetch } = useBuyerLibrary();
    const [personaFilters, setPersonaFilters] = useState(initial);
    const [caseFilters, setCaseFilters] = useState(initial);
    const [choice, setChoice] = useState<Choice | null>(null);
    const [showTop, setShowTop] = useState(false);
    const [preferList, setPreferList] = useState(true);
    const wide = useSyncExternalStore(subscribeScreen, () => window.matchMedia(wideScreen).matches, () => false);
    const directory = wide && preferList;
    const heading = useRef<HTMLHeadingElement>(null);
    const filters = byScenario ? caseFilters : personaFilters;
    const setFilters = byScenario ? setCaseFilters : setPersonaFilters;
    const { query, group } = filters;
    const { entries, groups, total } = useMemo(() => browseLibrary(data, byScenario, query, group), [data, byScenario, query, group]);
    const position = Math.max(0, entries.findIndex(entry => entry.item.id === filters.selected));
    const selected = entries[position];
    const page = Math.max(0, Math.min(filters.page, Math.ceil(entries.length / pageSize) - 1));
    const start = page * pageSize;
    const canBrowse = Boolean(data?.scenarios?.length && total > 0);
    const section = byScenario ? "Сценарии переговоров" : "Психотипы клиентов";

    useEffect(() => {
        if (!heading.current || typeof IntersectionObserver === "undefined") return;
        const observer = new IntersectionObserver(([entry]) => setShowTop(!entry.isIntersecting));
        observer.observe(heading.current);
        return () => observer.disconnect();
    }, []);

    function toTop() {
        heading.current?.focus({ preventScroll: true });
        heading.current?.scrollIntoView({ block: "start" });
    }

    function changePage(next: number) {
        setFilters({ ...filters, page: next, selected: entries[next * pageSize].item.id });
        toTop();
    }

    const noMatches = (
        <div className="library-panel grid min-h-56 content-center justify-items-center gap-2 p-6 text-center">
            <Icon name="search" size="xl" className="mb-1 text-ink-3" />
            <h2 className="text-xl font-bold tracking-tight">Ничего не нашли</h2>
            <p className="text-sm text-ink-3">Попробуйте другие слова или измените фильтр.</p>
        </div>
    );
    const controls = <CatalogFilters byScenario={byScenario} groups={groups} query={query} group={group} count={entries.length}
        total={total} directory={directory} position={position} set={(query, group) => setFilters({ ...initial, query, group })} />;

    return (
        <div className="library-theme min-h-(--screen-height) bg-[image:var(--library-backdrop)] bg-fixed">
            <div className="mx-auto max-w-[1390px] space-y-4 px-4 pt-2 pb-5 sm:px-6 lg:space-y-5 lg:px-[clamp(24px,2.65vw,44px)] lg:pt-4 library-short:space-y-3 library-short:pt-1.5">
                <header>
                    <Link href="/dialog" className="inline-flex min-h-10 items-center gap-2 rounded-full text-[13px] font-semibold text-ink-2 hover:text-ink library-short:min-h-8">
                        <Icon name="arrow-left" size="sm" /> Практика
                    </Link>
                    <div className="mt-1 flex flex-wrap items-center justify-between gap-4">
                        <h1 className="scroll-mt-14 text-[clamp(25px,2.48vw,38px)] leading-[1.15] font-[680] tracking-[-.05em]" ref={heading} tabIndex={-1}>
                            Библиотека переговоров
                        </h1>
                        <div className="flex w-full items-center gap-3 sm:w-auto">
                            <nav aria-label="Библиотека переговоров" className="flex w-full min-w-0 items-center gap-0.5 rounded-full bg-library-muted p-1 sm:w-auto">
                                <ViewLink active={!byScenario} count={data?.personas?.length ?? 0} />
                                <ViewLink active={byScenario} scenarios count={data?.scenarios?.length ?? 0} />
                            </nav>
                            {wide && canBrowse && <Presentation directory={directory} change={setPreferList} />}
                        </div>
                    </div>
                </header>
                {(isLoading || isError || !canBrowse) && <LibraryNotice loading={isLoading} failed={isError} available={canBrowse} retry={() => void refetch()} />}
                {canBrowse && <section aria-label={section} className={directory
                    ? "grid min-h-[min(668px,calc(var(--screen-height)-148px))] grid-cols-[minmax(0,0.92fr)_minmax(0,1.58fr)] gap-5 xl:gap-6 library-short:min-h-[min(556px,calc(var(--screen-height)-118px))]" : "space-y-4"}>
                    {directory ? (
                        <>
                            <div className="library-panel flex flex-col pb-3">
                                {controls}
                                {selected && <BuyerDirectory entries={entries} selected={selected} title={section}
                                    onSelect={index => setFilters({ ...filters, selected: entries[index].item.id, page: Math.floor(index / pageSize) })} />}
                            </div>
                            {selected ? <BuyerCard key={selected.item.id} entry={selected} query={query.trim()} onPick={setChoice} /> : noMatches}
                        </>
                    ) : (
                        <>
                            {controls}
                            {!entries.length ? noMatches : <div className="grid grid-cols-1 gap-4 md:grid-cols-2 xl:grid-cols-3">
                                {entries.slice(start, start + pageSize).map(entry => (
                                    <BuyerCard key={entry.item.id} entry={entry} query={query.trim()} compact onPick={setChoice} />
                                ))}
                            </div>}
                            {entries.length > pageSize && (
                                <nav aria-label="Страницы каталога" className="flex items-center justify-center gap-4 pt-2">
                                    <button type="button" className="library-circle" disabled={!page} aria-label="Предыдущая страница" onClick={() => changePage(page - 1)}>
                                        <Icon name="chevron-left" size="md" />
                                    </button>
                                    <span className="text-sm font-bold tabular-nums">{start + 1}–{Math.min(entries.length, start + pageSize)} из {entries.length}</span>
                                    <button type="button" className="library-circle" disabled={start + pageSize >= entries.length} aria-label="Следующая страница" onClick={() => changePage(page + 1)}>
                                        <Icon name="chevron-right" size="md" />
                                    </button>
                                </nav>
                            )}
                        </>
                    )}
                </section>}
                {data?.previewOnly && <p className="text-center text-xs text-ink-3">Предпросмотр без запуска ИИ</p>}
                {showTop && <button type="button" className="library-action fixed right-3 bottom-24 z-10 size-11 px-0! md:right-5 md:bottom-5"
                    aria-label="К началу библиотеки" onClick={toTop}><Icon name="arrow-up" size="lg" /></button>}
            </div>
            {choice && createPortal(<div className="library-theme"><LibraryDialog {...choice} close={() => setChoice(null)} /></div>, document.body)}
        </div>
    );
}
