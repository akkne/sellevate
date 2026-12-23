import { useState } from "react";
import { Icon } from "@/shared/components/icon";
import { Modal } from "@/shared/components/modal";
import type { Company, Scenario } from "../domain";
import { destination, useSession } from "../session";
import { BrandArt, CompanyMark, Empty, Heading, Search, normalized } from "./common";

const tabs = ["Каталог", "Инструкции", "Скрипты продаж", "Правила общения"];

function library(company: Company) {
    return [
        company.products.map(([title, rate, fit, scope, boundary]) => ({
            title, excerpt: fit, more: [rate, scope, boundary], labels: ["Стоимость", "Что входит", "Что уточнить"],
        })),
        company.guides.map(([title, summary, ...steps]) => ({
            title, excerpt: summary, more: steps, labels: steps.map((_, i) => `Шаг ${i + 1}`),
        })),
        company.scenarios.map(scenario => ({
            title: scenario.title, excerpt: scenario.goal, labels: ["Начало разговора", "Уточнение", "Договорённость"],
            more: scenario.turns.map(t => `«${t.client}» ${t.example}`),
        })),
        company.rules.map(([title, avoid, replace, reason]) => ({
            title, excerpt: reason, more: [avoid, replace], labels: ["Рискованная фраза", "Как сказать точнее"],
        })),
    ].flatMap((resources, category) => resources.map((resource, index) => ({ ...resource, category, index })));
}

function Script({ scenario }: { scenario: Scenario }) {
    return <ol className="space-y-5">{scenario.turns.map((turn, index) => <li className="space-y-2" key={index}>
        <p className="demo-note">{["Начало разговора", "Уточнение", "Договорённость"][index]}</p>
        <p className="rounded-xl bg-surface-3 p-3">{turn.client}</p>
        <p className="ml-5 rounded-xl bg-primary-soft p-3 font-semibold">{turn.example}</p>
        <p className="demo-note">{turn.advice}</p>
    </li>)}</ol>;
}

export function Library() {
    const { workspace: { company }, go } = useSession();
    const [active, select] = useState(0);
    const [query, change] = useState("");
    const [selected, setSelected] = useState<ReturnType<typeof library>[number] | null>(null);
    const search = normalized(query);
    const resources = library(company).filter(resource => search ?
        normalized([resource.title, resource.excerpt, ...resource.more].join(" ")).includes(search)
        : resource.category === active);
    return <>
        <Heading title="База знаний" note="Материалы вымышленной компании для учебных переговоров." />
        <header className="relative isolate overflow-hidden rounded-[22px] bg-company p-5 text-white sm:p-7">
            <BrandArt company={company} />
            <div className="relative sm:max-w-[65%]">
                <div className="flex items-center gap-2 text-sm font-bold text-company-light">
                    <CompanyMark company={company} size={34} />{company.sector}
                </div>
                <h2 className="my-3 text-4xl leading-none font-extrabold tracking-[-.045em] sm:text-5xl">{company.name}</h2>
                <p className="max-w-[56ch] text-sm leading-relaxed text-white/90">{company.description}</p>
            </div>
        </header>
        <div className="flex flex-wrap items-center justify-between gap-3">
            <div role="group" aria-label="Разделы базы знаний" className="flex flex-wrap gap-1">
                {tabs.map((tab, i) => <button key={tab} onClick={() => { select(i); change(""); }}
                    className="min-h-10 rounded-xl px-3 text-sm font-bold text-ink-secondary hover:bg-bg-2 aria-pressed:bg-ink aria-pressed:text-surface"
                    aria-pressed={!search && i === active}>{tab}</button>)}
            </div>
            <Search label="Поиск по всей базе" value={query} onChange={change}/>
        </div>
        {search && <p role="status" className="demo-note">Совпадений во всех разделах — {resources.length}</p>}
        <div className="divide-y divide-line rounded-[20px] border border-line bg-surface">
            {resources.map(resource => <button className="flex w-full items-center gap-3 px-4 py-4 text-left first:rounded-t-[20px] last:rounded-b-[20px] hover:bg-surface-3 sm:gap-5 sm:px-6 sm:py-5"
                key={`${resource.category}-${resource.index}`} onClick={() => setSelected(resource)} aria-haspopup="dialog">
                <span className="hidden size-11 shrink-0 place-items-center rounded-xl bg-surface-3 text-ink-2 sm:grid">
                    <Icon name={([ "briefcase", "book", "message", "compass" ] as const)[resource.category]} size={20} />
                </span>
                <span className="flex min-w-0 flex-1 flex-wrap items-center justify-between gap-x-4 gap-y-2">
                    <span className="min-w-0 flex-1 basis-65">
                        {search && <span className="demo-note">{tabs[resource.category]}</span>}
                        <strong className="block leading-tight">{resource.title}</strong>
                        <span className="demo-note mt-1.5 block max-w-[68ch]">{resource.excerpt}</span>
                    </span>
                    {resource.category === 0 && <span className="text-sm font-bold">{resource.more[0]}</span>}
                </span>
                <Icon name="chevron-right" className="shrink-0" size={18} />
            </button>)}
            {!resources.length && <Empty text="Ничего не найдено. Проверьте написание или сократите запрос."/>}
        </div>
        {selected && <Modal open onClose={() => setSelected(null)} title={selected.title} size="lg" footer={<>
            <button className="demo-control" onClick={() => setSelected(null)}>К материалам</button>
            {selected.category === 2 && <button className="demo-primary" onClick={() => go(destination({ kind: "call", index: selected.index }))}>Тренироваться</button>}
        </>}>
            <p className="demo-note mb-3">{company.name} · Синтетические данные</p>
            <p className="mb-5 text-base font-semibold">{selected.excerpt}</p>
            {selected.category === 2 ? <Script scenario={company.scenarios[selected.index]}/> : <dl className="space-y-4">
                {selected.more.map((line, i) => <div key={i}>
                    <dt className="mb-1 font-extrabold">{selected.labels[i]}</dt><dd className="leading-relaxed">{line}</dd>
                </div>)}
            </dl>}
        </Modal>}
    </>;
}
