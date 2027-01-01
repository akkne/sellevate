import { useLayoutEffect, useRef } from "react";
import { Icon } from "@/shared/components/icon";
import { category, type CatalogEntry } from "./buyer-catalog-data";
import { BuyerPortrait, ScenarioPhoto } from "./buyer-portrait";

export function BuyerDirectory({ entries, selected, title, onSelect }: {
    entries: CatalogEntry[];
    selected: CatalogEntry;
    title: string;
    onSelect: (index: number) => void;
}) {
    const list = useRef<HTMLDivElement>(null);

    // Keep the selection visible when a search narrows the list or a tab is restored.
    useLayoutEffect(() => {
        const container = list.current;
        const row = container?.querySelector("input:checked")?.parentElement;
        if (!container || !row) return;
        const bottom = row.offsetTop + row.offsetHeight + parseFloat(getComputedStyle(container).paddingBottom || "0");
        if (row.offsetTop < container.scrollTop) container.scrollTop = row.offsetTop;
        else if (bottom > container.scrollTop + container.clientHeight) container.scrollTop = bottom - container.clientHeight;
    }, [entries, selected]);

    return (
        <fieldset className="relative min-h-[328px] min-w-0 flex-1">
            <legend className="sr-only">{title}</legend>
            <div ref={list} className="absolute inset-0 overflow-y-auto overscroll-contain px-2.5 pb-4 [mask-image:linear-gradient(black_calc(100%-16px),transparent)] [scrollbar-width:thin]">
                {entries.map((entry, index) => {
                    const { item } = entry;
                    const active = entry === selected;
                    return (
                        <label key={item.id} className={`flex min-h-[70px] cursor-pointer items-center gap-3 rounded-[16px] px-3 py-2.5 transition-colors has-focus-visible:outline-2 has-focus-visible:-outline-offset-4 has-focus-visible:outline-current ${active
                            ? "bg-library-selected text-library-on-selected" : "hover:bg-bg-2"}`}>
                            <input className="sr-only" type="radio" name="library-entry"
                                checked={active} onChange={() => onSelect(index)} />
                            {entry.kind === "persona"
                                ? <BuyerPortrait id={item.id} className="size-12 rounded-full" />
                                : <ScenarioPhoto industry={entry.item.industry} thumbnail />}
                            <span className="min-w-0 flex-1">
                                <span className="block text-[14px] leading-snug font-bold tracking-[-.02em]">{item.title}</span>
                                <span className={`mt-1 block text-[12px] leading-tight ${active ? "opacity-80" : "text-ink-3"}`}>{category(entry)}</span>
                            </span>
                            {active && <Icon name="arrow-right" size="md" className="shrink-0" />}
                        </label>
                    );
                })}
            </div>
        </fieldset>
    );
}

export function CatalogFilters({ byScenario, groups, query, group, count, total, directory, position, set }: {
    byScenario: boolean;
    groups: string[];
    query: string;
    group: string;
    count: number;
    total: number;
    directory: boolean;
    position: number;
    set: (query: string, group: string) => void;
}) {
    const search = useRef<HTMLInputElement>(null);
    const filtered = !!(group || query.trim());
    return (
        <div className={directory ? "px-4 pt-4 pb-2" : "flex flex-wrap items-center gap-x-3 gap-y-2"}>
            <div className={`relative flex min-w-0 items-center ${directory ? "w-full" : "min-w-[min(100%,210px)] flex-1"}`}>
                <label htmlFor="buyer-search" className="sr-only">{byScenario ? "Поиск по сценариям" : "Поиск по психотипам"}</label>
                <Icon name="search" className="pointer-events-none absolute left-3.5 text-ink-3" size="md" />
                <input ref={search} type="search" id="buyer-search" className={`library-field pr-10! pl-10! ${directory ? "" : "bg-library-paper!"}`}
                    value={query} onChange={event => set(event.target.value, group)}
                    placeholder={byScenario ? "Сценарий, отрасль или задача" : "Характер или реплика"} />
                {query && <button type="button" aria-label="Очистить поиск" className="absolute right-0 grid size-11 place-items-center rounded-full"
                    onClick={() => {
                        search.current?.focus();
                        set("", group);
                    }}><Icon name="close" size="sm" /></button>}
            </div>
            <div className={directory ? "mt-1 flex min-w-0 items-center justify-between gap-2" : "w-full sm:w-[242px]"}>
                <label className={`relative flex min-w-0 items-center gap-1 ${directory ? "flex-1" : "w-full"}`}>
                    <span className="sr-only">{byScenario ? "Отрасль" : "Мотив клиента"}</span>
                    <select className={`library-field appearance-none truncate pr-9! ${directory ? "bg-transparent! pl-1.5!" : "bg-library-paper!"}`}
                        value={group} onChange={event => set(query, event.target.value)}>
                        <option value="">{byScenario ? "Все отрасли" : "Все мотивы"}</option>
                        {groups.map(name => <option key={name}>{name}</option>)}
                    </select>
                    <Icon name="chevron-down" size="sm" className="pointer-events-none absolute right-3" />
                </label>
                {directory && !filtered && <p className="shrink-0 pr-1 text-[12px] font-semibold text-ink-3 tabular-nums">
                    {position + 1} из {total}
                </p>}
            </div>
            {filtered && <div className={`flex flex-wrap items-center justify-between gap-2 ${directory ? "px-1" : "w-full sm:ml-auto sm:w-auto sm:gap-4"}`}>
                <p role="status" className="text-[12px] font-semibold text-ink-3 tabular-nums">Найдено {count} из {total}</p>
                <button type="button" className="min-h-10 text-[12px] font-bold underline underline-offset-2" onClick={() => {
                    search.current?.focus();
                    set("", "");
                }}>Сбросить фильтры</button>
            </div>}
        </div>
    );
}
