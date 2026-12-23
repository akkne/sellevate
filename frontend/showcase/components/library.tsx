import { useEffect, useMemo, useRef, useState } from "react";
import { Icon, type IconName } from "@/shared/components/icon";
import { rates } from "../data/quotes";
import { kindNames, library, materialRoute, playbooks, sections, download, workingCopy, type Material } from "../knowledge";
import { useCheckpoint, useSession } from "../session";
import { ask } from "../training";
import { Back, BrandArt, CompanyMark, Empty, Heading, Search, normalized } from "./common";
import { Article, Calculator } from "./materials";
import { Channels } from "./reply";

const icons: IconName[] = ["briefcase", "book", "message", "compass", "edit"];

function Links({ items }: { items: Material[] }) {
    const { go } = useSession();
    return <div className="kb-links">{items.map(item => <button key={item.key} className="kb-reference"
        onClick={() => go(materialRoute(item.category, item.index))}>
        <Icon name={icons[item.category]} size={18}/><span><small>{kindNames[item.category]}</small>{item.title}</span>
        <Icon name="chevron-right" size={16}/>
    </button>)}</div>;
}

interface Response {
    answer: string;
    sources: string[];
}

function AskLibrary({ items }: { items: Material[] }) {
    const { workspace: { company } } = useSession();
    const [query, edit] = useCheckpoint("question", "");
    const [result, receive] = useCheckpoint<(Response & { query: string }) | null>("knowledge-answer", null);
    const [pending, wait] = useState(false);
    const [error, fail] = useState("");
    const current = useRef<AbortController | null>(null);
    useEffect(() => () => current.current?.abort(), []);
    const example = {
        freight: "Сколько стоят 3 м³ до склада в Москве, если масса 900 кг?",
        homes: "Как проверить дорогу до школы без раскрытия адреса?",
        software: "Сколько стоят 50 мест «Потока» на год и пилот?",
    }[company.id];
    async function send() {
        if (pending || !query.trim()) return;
        const request = new AbortController();
        current.current = request;
        wait(true);
        fail("");
        try {
            const response = await ask<Response>("knowledge", { industry: company.id, text: query.trim() }, request.signal);
            if (!request.signal.aborted) receive({ ...response, query });
        } catch (reason) {
            if (!request.signal.aborted) fail((reason as Error).message);
        } finally {
            if (!request.signal.aborted) wait(false);
        }
    }

    return <section className="demo-panel kb-assistant">
        <h2 className="demo-title"><Icon name="sparkle" size={21}/>Спросить Astra</h2>
        <p className="demo-note">По материалам компании «{company.name}»</p>
        <form onSubmit={event => { event.preventDefault(); void send(); }}>
            <textarea className="demo-input" aria-label="Вопрос по базе знаний" value={query} disabled={pending}
                placeholder="Задайте вопрос о продукте или ситуации…" maxLength={600} rows={3} onChange={event => edit(event.target.value)}/>
            <div className="flex flex-wrap items-center justify-between gap-2">
                <button type="button" className="demo-link" disabled={pending} onClick={() => edit(example)}>Пример вопроса</button>
                <button type="submit" className="demo-primary" disabled={pending || !query.trim()}>{pending ? "Ищем…" : "Спросить"}<Icon name="arrow-up" size={16}/></button>
            </div>
            <small>Пишите только о вымышленных ситуациях.</small>
        </form>
        {error && <p className="mt-3 text-sm text-negative" role="alert">{error}</p>}
        {result && !pending && !error && <div className="kb-answer" aria-live="polite">
            <b>{result.query}</b>
            <p>{result.answer}</p>
            {result.sources.length > 0 && <>
                <h3>Источники</h3>
                <Links items={result.sources.flatMap(key => items.filter(item => item.key === key))}/>
            </>}
        </div>}
    </section>;
}

function Reader({ item, items, searching }: { item: Material; items: Material[]; searching: boolean }) {
    const { workspace: { company }, go } = useSession();
    const { category, index } = item;
    const script = category === 2 ? index : category === 0 ? rates[company.id][index].links[0]
        : playbooks[company.id].findIndex(book => (category === 4 ? rates[company.id][book.related[0]].links[2] :
            book.related[category === 1 ? 1 : 2]) === index);
    const book = playbooks[company.id][script] ?? playbooks[company.id][0];
    const [product, guide, rule, training] = book.related;
    const [, productGuide, form] = rates[company.id][category === 0 ? index : product].links;
    const keys = [`4-${form}`, `2-${script}`, `1-${category === 0 ? productGuide : guide}`, `3-${rule}`, `0-${product}`];
    const related = keys.filter(key => key !== item.key).flatMap(key => items.filter(r => r.key === key));
    return <>
        <div className="flex flex-wrap items-center justify-between gap-2">
            <Back onClick={() => go({ page: "library", category })}>{searching ? "К результатам поиска" : ["Назад в каталог", "К инструкциям", "К скриптам продаж", "К правилам общения", "К шаблонам"][category]}</Back>
            {category !== 4 && <button className="demo-control" onClick={() =>
                download(item.title, workingCopy(company, item.title, [item.excerpt, ...item.paragraphs]))}>
                <Icon name="arrow-up" className="rotate-180" size={16}/>Скачать материал
            </button>}
        </div>
        <div className="kb-layout">
            <article className="demo-panel kb-article">
                <div className="kb-breadcrumb"><CompanyMark company={company} size={26}/>{company.name}<Icon name="chevron-right" size={14}/>{sections[category]}</div>
                <h1 className="screen-title">{item.title}</h1>
                <p className="kb-intro">{item.excerpt}</p>
                <Article item={item}/>
            </article>
            <aside className="kb-side">
                {category === 0 && <Calculator index={index}/>}
                <section className="demo-panel">
                    <h2 className="demo-title">По этой теме</h2><Links items={related}/>
                </section>
                <section className="demo-panel kb-training">
                    <p className="demo-note">Отработать с клиентом</p>
                    <h2 className="demo-title">{company.scenarios[training].title}</h2>
                    <Channels index={training} short/>
                </section>
            </aside>
        </div>
    </>;
}

export function Library() {
    const { workspace: { company }, route, go } = useSession();
    const [query, edit] = useCheckpoint("library-query", "");
    const items = useMemo(() => library(company), [company]);
    const category = route.category ?? 0;
    const item = items.find(row => row.key === route.material);
    const find = normalized(query);
    if (item) return <Reader key={item.key} item={item} items={items} searching={!!find}/>;

    const results = items.filter(row => find
        ? normalized([row.title, row.excerpt, ...row.paragraphs].join(" ")).includes(find)
        : row.category === category);
    return <>
        <Heading title="База знаний">
            <Search label="Поиск по материалам" value={query} onChange={edit}/>
        </Heading>
        <div className="kb-layout">
            <section className="demo-panel kb-index">
                <div className="kb-filter" role="group" aria-label="Разделы базы знаний">
                    {sections.map((tab, i) => <button key={tab} aria-pressed={!find && category === i}
                        onClick={() => { edit(""); go({ page: "library", category: i }); }}>
                        {tab} <small>{items.filter(entry => entry.category === i).length}</small>
                    </button>)}
                </div>
                {find && <div className="mb-2 flex items-center justify-between text-sm">
                    <span>Найдено материалов — {results.length}</span>
                    <button className="demo-link" onClick={() => edit("")}>Очистить поиск</button>
                </div>}
                {results.map(entry => <button className="kb-row" key={entry.key} onClick={() => go(materialRoute(entry.category, entry.index))}>
                    <span className={`kb-symbol doc-${entry.category}`}><Icon name={icons[entry.category]} size={20}/></span>
                    <span className="kb-text">
                        {find && <small>{kindNames[entry.category]}</small>}
                        <b>{entry.title}</b><span>{entry.excerpt}</span>
                        {entry.category === 0 && <strong>{company.products[entry.index][1]}</strong>}
                        {entry.category === 2 && <strong>Вариантов ответа — {playbooks[company.id][entry.index].branches.length}</strong>}
                    </span>
                    <Icon name="chevron-right" size={18}/>
                </button>)}
                {results.length === 0 && <Empty text="По запросу ничего не нашлось. Уточните слово или спросите Astra."/>}
            </section>
            <aside className="kb-side">
                <section className="kb-banner">
                    <BrandArt company={company}/><CompanyMark company={company} size={44}/>
                    <h2>{company.name}</h2><p>{company.sector}</p>
                </section>
                <AskLibrary items={items}/>
                <section className="demo-panel">
                    <h2 className="demo-title">Рабочие шаблоны</h2>
                    <Links items={items.filter(entry => entry.category === 4)}/>
                </section>
            </aside>
        </div>
    </>;
}
