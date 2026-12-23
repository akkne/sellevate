"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { useEffect, useRef, useState } from "react";
import { createPortal } from "react-dom";
import { Icon } from "@/shared/components/icon";
import { findPersonaExample, matchesScenario, useBuyerLibrary } from "@/features/dialog/hooks/use-buyer-library";
import type { BuyerPersona, BuyerScenario } from "@/features/dialog/hooks/use-dialog";
import { LibraryDialog } from "./buyer-library";
import { BuyerPortrait } from "./buyer-portrait";
import styles from "./buyer-catalog.module.css";

type Choice = { scenarioId: string; personaId?: string };
type PickScenario = (choice: Choice) => void;

// Show different motivations and industries side by side before repeating a group.
function mixGroups<T>(items: T[], groupOf: (item: T) => string) {
    const rows: T[][] = [];
    const positions = new Map<string, number>();
    for (const item of items) {
        const group = groupOf(item);
        const row = positions.get(group) ?? 0;
        (rows[row] ??= []).push(item);
        positions.set(group, row + 1);
    }
    return rows.flat();
}

function SampleLines({ persona, initial }: { persona: BuyerPersona; initial: number }) {
    const [example, setExample] = useState(initial);
    return (
        <div className={styles.sample}>
            <blockquote aria-live="polite" aria-atomic="true">«{persona.examples[example]}»</blockquote>
            {persona.examples.length > 1 && (
                <button type="button" className={styles.another}
                    aria-label={`Другая реплика · ${persona.title}`}
                    onClick={() => setExample(current => (current + 1) % persona.examples.length)}>
                    <span className={styles.dots} aria-hidden="true">
                        {persona.examples.map((_, position) => <span key={position} data-current={position === example} />)}
                    </span>
                    Другая реплика <Icon name="arrow-right" size={14} />
                </button>
            )}
        </div>
    );
}

function PersonaCard({ persona, index, query, initialExample, cases, onPick }: {
    query: string;
    persona: BuyerPersona;
    initialExample: number;
    index: number;
    cases: BuyerScenario[];
    onPick: PickScenario;
}) {
    const titleId = `persona-${persona.id}`;
    return (
        <article className={styles.card} aria-labelledby={titleId}>
            <div className={styles.identity}>
                <BuyerPortrait index={index} />
                <div>
                    <p className={styles.focus}>{persona.focus}</p>
                    <h2 id={titleId}>{persona.title}</h2>
                </div>
            </div>
            <p className={styles.story}>{persona.description}</p>
            <SampleLines key={query} persona={persona} initial={initialExample} />
            <div className={styles.suggestions}>
                <p>Подходящие сценарии</p>
                {cases.map(item => (
                    <button key={item.id} type="button" aria-haspopup="dialog" onClick={() => onPick({ personaId: persona.id, scenarioId: item.id })}>
                        {item.title}<Icon name="chevron-right" size="sm" className="shrink-0" />
                    </button>
                ))}
            </div>
        </article>
    );
}

function ScenarioCard({ item, persona, index, onPick }: {
    item: BuyerScenario;
    persona?: BuyerPersona;
    index: number;
    onPick: PickScenario;
}) {
    const titleId = `case-${item.id}`;
    return (
        <article className={styles.card} aria-labelledby={titleId}>
            <div className={styles.identity}>
                {persona && <BuyerPortrait index={index} />}
                <div>
                    <p className={styles.focus}>{item.industry}</p>
                    <h2 id={titleId}>{item.title}</h2>
                </div>
            </div>
            <p className={styles.story}>{item.brief}</p>
            <div className={styles.goal}>
                <Icon name="target" size="md" className="shrink-0" />
                <div><h3>Ваша цель</h3><p>{item.goal}</p></div>
            </div>
            <div className={styles.prepare}>
                {persona && <p><span>Психотип по сценарию</span>{persona.title}</p>}
                <button className="btn btn-outline" type="button" aria-haspopup="dialog" aria-label={`Настроить разговор · ${item.title}`}
                    onClick={() => onPick({ scenarioId: item.id })}>
                    Настроить разговор <Icon name="arrow-right" size="sm" />
                </button>
            </div>
        </article>
    );
}

export function BuyerCatalog() {
    const byScenario = useSearchParams().get("view") === "scenarios";
    const { data, isLoading, isError, refetch } = useBuyerLibrary();
    const [personaFilters, setPersonaFilters] = useState({ query: "", group: "" });
    const [caseFilters, setCaseFilters] = useState({ query: "", group: "" });
    const [choice, setChoice] = useState<Choice | null>(null);
    const [showTop, setShowTop] = useState(false);
    const heading = useRef<HTMLHeadingElement>(null);
    const filters = byScenario ? caseFilters : personaFilters;
    const setFilters = byScenario ? setCaseFilters : setPersonaFilters;
    const personas = data?.personas ?? [];
    const scenarios = data?.scenarios ?? [];
    const byId = new Map(scenarios.map(item => [item.id, item]));
    const owners = new Map<string, number>();
    personas.forEach((card, index) => card.scenarioIds.forEach(id => owners.set(id, index)));
    const groups = [...new Set(byScenario ? scenarios.map(item => item.industry) : personas.map(item => item.focus))]
        .sort((a, b) => a.localeCompare(b, "ru"));
    const visibleCases = byScenario ? scenarios.filter(item => matchesScenario(item, filters.query, filters.group)) : [];
    const visiblePersonas = byScenario ? [] : personas.flatMap((item, index) => {
        const example = findPersonaExample(item, filters.query, filters.group);
        return example < 0 ? [] : [{ item, index, example }];
    });
    const total = byScenario ? scenarios.length : personas.length;
    const count = visibleCases.length + visiblePersonas.length;
    const filtering = !!(filters.group || filters.query.trim());
    const canBrowse = scenarios.length > 0 && (byScenario || personas.length > 0);
    const reset = () => setFilters({ query: "", group: "" });

    useEffect(() => {
        if (!heading.current || typeof IntersectionObserver === "undefined") return;
        const observer = new IntersectionObserver(([entry]) => setShowTop(!entry.isIntersecting));
        observer.observe(heading.current);
        return () => observer.disconnect();
    }, []);

    return (
        <div className={`page container ${styles.catalog}`}>
            <header className={styles.head}>
                <Link href="/dialog" className="back-link"><Icon name="arrow-left" size="sm" /> Практика</Link>
                <h1 className="screen-title" ref={heading} tabIndex={-1}>Библиотека переговоров</h1>
                <p>Сравните, как говорят разные клиенты. Для тренировки можно сочетать любой психотип и сценарий.</p>
            </header>
            <div className={styles.toolbar}>
                <nav aria-label="Библиотека переговоров" className={styles.switcher}>
                    <Link href="/dialog/library" scroll={false} aria-current={!byScenario ? "page" : undefined}>
                        Психотипы {personas.length > 0 && <span>{personas.length}</span>}
                    </Link>
                    <Link href="/dialog/library?view=scenarios" scroll={false} aria-current={byScenario ? "page" : undefined}>
                        Сценарии {scenarios.length > 0 && <span>{scenarios.length}</span>}
                    </Link>
                </nav>
                {canBrowse && (
                    <div className={styles.filters}>
                        <label className="field-wrap has-ic">
                            <span className="sr-only">{byScenario ? "Поиск по сценариям" : "Поиск по психотипам"}</span>
                            <Icon name="search" className="lead-ic" size="md" />
                            <input type="search" className="field w-full"
                                value={filters.query} onChange={event => setFilters({ ...filters, query: event.target.value })}
                                placeholder={byScenario ? "Сценарий, отрасль или задача" : "Характер или реплика"} />
                        </label>
                        <label>
                            <span className="sr-only">{byScenario ? "Отрасль" : "Мотив клиента"}</span>
                            <select className="field w-full cursor-pointer" value={filters.group}
                                onChange={event => setFilters({ ...filters, group: event.target.value })}>
                                <option value="">{byScenario ? "Все отрасли" : "Все мотивы"}</option>
                                {groups.map(name => <option key={name}>{name}</option>)}
                            </select>
                        </label>
                    </div>
                )}
            </div>
            {isLoading ? <p className={styles.notice} role="status">Загружаем библиотеку…</p>
                : (isError || !canBrowse) && (
                    <div className={styles.notice}>
                        <p role="alert">{canBrowse ? "Не удалось обновить библиотеку. Показаны сохранённые данные."
                            : "Не удалось загрузить библиотеку переговоров."}</p>
                        <button className="btn btn-outline" type="button" onClick={() => void refetch()}>Повторить</button>
                    </div>
                )}
            {canBrowse && (
                <>
                    <div className={styles.count}>
                        <p role="status">{filtering ? `Найдено ${count} из ${total}`
                            : byScenario ? `Отраслей · ${groups.length}` : `Мотивов клиента · ${groups.length}`}</p>
                        {filtering && <button type="button" onClick={reset}>Сбросить фильтры</button>}
                        {!filtering && data?.previewOnly && <span>Предпросмотр без запуска ИИ</span>}
                    </div>
                    {count === 0 && (
                        <div className={styles.notice}>
                            <h2>Ничего не нашли</h2>
                            <p>Попробуйте другие слова или измените фильтр.</p>
                        </div>
                    )}
                    <section className={styles.grid} aria-label={byScenario ? "Сценарии переговоров" : "Психотипы клиентов"}>
                        {mixGroups(visiblePersonas, entry => entry.item.focus).map(({ item, index, example }) => (
                            <PersonaCard key={item.id} persona={item} query={filters.query.trim()} index={index} initialExample={example}
                                cases={item.scenarioIds.flatMap(id => byId.get(id) ?? [])} onPick={setChoice} />
                        ))}
                        {mixGroups(visibleCases, item => item.industry).map(item => {
                            const index = owners.get(item.id) ?? -1;
                            return <ScenarioCard key={item.id} item={item} persona={personas[index]} index={index} onPick={setChoice} />;
                        })}
                    </section>
                </>
            )}
            {showTop && <button type="button" className={styles.top} aria-label="К началу библиотеки"
                onClick={() => { heading.current?.focus(); heading.current?.scrollIntoView({ block: "start" }); }}>
                <Icon name="arrow-up" size="lg" />
            </button>}
            {choice && createPortal(<LibraryDialog {...choice} close={() => setChoice(null)} />, document.body)}
        </div>
    );
}
