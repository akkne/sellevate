import { useState } from "react";
import { Icon, type IconName } from "@/shared/components/icon";
import { Modal } from "@/shared/components/modal";
import { Wordmark } from "@/shared/components/wordmark";
import { companies } from "../data/organizations";
import { type Role, type Person } from "../domain";
import { type Section, useSession } from "../session";
import { CompanyMark, Empty, PersonLabel, Search, normalized } from "./common";

const navigation: Record<Section, [string, IconName]> = {
    overview: ["Аналитика", "grid"], team: ["Моя команда", "users"], tasks: ["Задания", "target"],
    course: ["Обучение", "book"], practice: ["Практика", "mic"], library: ["База знаний", "layers"],
    reviews: ["Разборы", "message"], personal: ["Мой прогресс", "trophy"],
};

const byRole: Record<Role, Section[]> = {
    director: ["overview", "team", "tasks", "course", "practice", "library", "reviews", "personal"],
    coach: ["course", "tasks", "team", "library", "practice", "reviews", "personal"],
    rep: ["personal", "tasks", "practice", "course", "library", "reviews"],
};

type Dialog = "company" | "actor" | "people" | "menu" | "reset" | null;

function ActorDialog({ all, close, expand }: { all: boolean; close: () => void; expand: () => void }) {
    const { workspace: { people, company }, actor, as } = useSession();
    const [query, setQuery] = useState("");
    const list = all ? people.filter(p => p.role === "rep" && normalized(p.name).includes(normalized(query)))
        : [people[0], people[1], actor.role === "rep" ? actor : people[3]];
    function caption(p: Person) {
        if (all) return `${p.title} · ${company.groups[p.squad!][0]}`;
        return p.role === "director" ? "Руководитель отдела продаж" : p.role === "coach" ? "Специалист по обучению" : "Сотрудник отдела продаж";
    }
    return <Modal open onClose={close} title={all ? "Сотрудники отдела продаж" : "Выберите роль"}>
        <p className="demo-note mb-4">{company.name}. Все имена и показатели синтетические.</p>
        <div className="space-y-2">
            {all && <Search label="Поиск по имени" value={query} onChange={setQuery} />}
            {list.map(person => <button key={person.id} className="demo-option justify-between" aria-pressed={person === actor}
                onClick={() => { as(person); close(); }}>
                <PersonLabel person={person} hint={caption(person)} size={40} />
                <Icon name={person === actor ? "check" : "chevron-right"} size={18} />
            </button>)}
            {list.length === 0 && <Empty text="Такого сотрудника нет. Попробуйте другую часть имени." />}
            {!all && <button className="demo-link mt-2" onClick={expand}>Выбрать другого сотрудника <Icon name="chevron-right" size={16}/></button>}
        </div>
    </Modal>;
}

function CompanyDialog({ close }: { close: () => void }) {
    const { workspace, switchCompany } = useSession();
    return <Modal open onClose={close} title="Демонстрационные компании">
        <p className="demo-note mb-4">Все три компании вымышлены. При переключении история каждой команды сохраняется до сброса.</p>
        <div className="space-y-2">{companies.map(company => <button key={company.id} className="demo-option" aria-pressed={workspace.company === company}
            onClick={() => { switchCompany(company); close(); }}>
            <CompanyMark company={company} size={46}/>
            <span className="min-w-0 flex-1"><strong className="block text-base">{company.name}</strong>
                <span className="demo-note">{company.sector}</span></span>
            <Icon name={workspace.company === company ? "check" : "chevron-right"} size={19}/>
        </button>)}</div>
    </Modal>;
}

export function Synthetic() {
    return <span className="inline-flex items-center gap-1.5 text-xs leading-tight font-semibold whitespace-nowrap text-ink-secondary">
        <span aria-hidden="true" className="size-2 rounded-full bg-primary ring-1 ring-ink/15" />Синтетические данные
    </span>;
}

export function Navigation({ reset, startTour, touring }: { reset: () => void; startTour: () => void; touring: boolean }) {
    const { actor, workspace: { company }, route, go } = useSession();
    const [dialog, setDialog] = useState<Dialog>(null);
    const [dark, setDark] = useState(() => document.documentElement.dataset.theme === "dark");
    const role = actor.role === "director" ? "Руководитель" : actor.role === "coach" ? "Специалист по обучению" : "Сотрудник";
    const close = () => setDialog(null);
    const items = byRole[actor.role];

    function links(compact = false) {
        return (compact ? items.slice(0, 3) : items).map((page, index) => {
            const [label, icon] = navigation[page];
            const active = page === route.page;
            return <div key={page} className={compact ? "min-w-0 flex-1" : ""}>
                {!compact && index === 3 && <hr className="mx-3 my-4 border-line" />}
                <button aria-current={active ? "page" : undefined} onClick={() => { go({ page }); close(); }}
                    className={`flex w-full rounded-xl font-semibold text-ink-secondary hover:bg-surface-3 aria-[current=page]:bg-primary-soft aria-[current=page]:font-bold aria-[current=page]:text-primary-ink ${compact ? "flex-col items-center gap-1 py-2 text-[.7rem]" : "min-h-11 items-center gap-3 px-3 text-left text-sm"}`}>
                    <Icon name={icon} size={compact ? 21 : 18}/>{label}
                </button>
            </div>;
        });
    }

    const controls = <div className="mt-auto space-y-0.5 border-t border-line pt-3">
        <button className="flex min-h-10 w-full items-center gap-3 rounded-xl px-3 text-left text-sm text-ink-secondary hover:bg-surface-3"
            onClick={() => {
                if (dark) document.documentElement.removeAttribute("data-theme");
                else document.documentElement.dataset.theme = "dark";
                setDark(!dark);
            }}><Icon name={dark ? "sun" : "moon"} size={18} />{dark ? "Светлая тема" : "Тёмная тема"}</button>
        <button className="flex min-h-10 w-full items-center gap-3 rounded-xl px-3 text-left text-sm text-ink-secondary hover:bg-surface-3"
            onClick={() => setDialog("reset")}>
            <svg width="18" height="18" aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeLinecap="round" strokeWidth="1.7"><path d="M3 11a9 9 0 1 1 2.4 7M3 4v7h7"/></svg>
            Сбросить демо
        </button>
        <p className="px-3 pt-1.5 text-xs text-ink-secondary">Автосброс через 30 минут бездействия</p>
    </div>;

    return <>
        <header className="flex flex-wrap items-center gap-x-3 gap-y-2 border-b border-line bg-surface px-3 py-3 lg:sticky lg:top-0 lg:z-40 lg:flex-nowrap lg:px-0 lg:py-0 print:hidden">
            <div className="shrink-0 lg:flex lg:h-18 lg:w-54 lg:items-center lg:border-r lg:border-line lg:px-5">
                <Wordmark size={26}/>
            </div>
            <div className="order-last flex w-full flex-wrap gap-2 lg:order-0 lg:w-auto lg:flex-1 lg:flex-nowrap">
                <button className="flex min-w-0 flex-1 items-center gap-2 rounded-xl bg-surface-3 px-2 py-1.5 text-left hover:bg-bg-2 lg:flex-initial lg:bg-transparent lg:px-3"
                    aria-label={`Сменить компанию, ${company.name}`} aria-haspopup="dialog" onClick={() => setDialog("company")}>
                    <span className="max-[360px]:hidden"><CompanyMark company={company} size={32} /></span>
                    <span className="min-w-0 flex-1">
                        <span className="block truncate text-[.9rem] leading-tight font-extrabold">{company.name}</span>
                        <span className="mt-0.5 hidden text-xs leading-tight text-ink-secondary md:block lg:hidden xl:block">{company.sector}</span>
                    </span>
                    <Icon name="chevron-down" className="shrink-0" size={16}/>
                </button>
                <span className="hidden h-8 self-center border-l border-line lg:block" />
                <button className="flex min-w-0 flex-1 items-center justify-between gap-2 rounded-xl bg-surface-3 px-2 py-1.5 text-left hover:bg-bg-2 lg:flex-initial lg:bg-transparent lg:px-3"
                    aria-label={`Сменить роль, ${role}, ${actor.name}`} aria-haspopup="dialog" onClick={() => setDialog("actor")}>
                    <span className="hidden md:block lg:hidden xl:block"><PersonLabel person={actor} hint={role} size={32}/></span>
                    <span className="truncate text-[.85rem] font-bold md:hidden lg:block xl:hidden">{actor.role === "coach" ? "Методист" : role}</span>
                    <Icon name="chevron-down" className="shrink-0" size={16}/>
                </button>
            </div>
            <div className="ml-auto flex items-center gap-3 lg:mr-5">
                <span className="hidden sm:inline-flex"><Synthetic /></span>
                <button className="demo-control" onClick={startTour}>
                    <Icon name="compass" size={18}/>{touring ? "Завершить" : "Экскурсия"}
                </button>
            </div>
            <span className="order-last w-full sm:hidden"><Synthetic /></span>
        </header>
        <aside className="absolute top-18 bottom-0 left-0 hidden w-54 border-r border-line bg-surface lg:block print:hidden!">
            <div className="sticky top-18 flex h-[calc(var(--screen-height)-4.5rem)] flex-col gap-6 overflow-y-auto px-3 py-5">
                <nav aria-label="Разделы" className="space-y-1">{links()}</nav>
                {controls}
            </div>
        </aside>
        <nav aria-label="Быстрый доступ" className="fixed inset-x-0 bottom-0 z-30 flex gap-1 border-t border-line bg-surface p-1.5 pb-[max(.35rem,env(safe-area-inset-bottom))] lg:hidden print:hidden">
            {links(true)}
            <button className="flex min-w-0 flex-1 flex-col items-center gap-1 rounded-xl py-2 text-[.7rem] font-bold text-ink-secondary hover:bg-surface-3"
                onClick={() => setDialog("menu")}><Icon name="layers" size={21}/>Все разделы</button>
        </nav>
        {dialog === "menu" && <Modal open title="Все разделы" onClose={close}>
            <nav aria-label="Разделы" className="mb-4 space-y-1">{links()}</nav>{controls}
        </Modal>}
        {dialog === "company" && <CompanyDialog close={close} />}
        {(dialog === "actor" || dialog === "people") && <ActorDialog all={dialog === "people"} close={close} expand={() => setDialog("people")} />}
        {dialog === "reset" && <Modal open size="sm" title="Сбросить демоверсию?" onClose={close} footer={<>
            <button className="demo-control" onClick={close}>Отмена</button>
            <button className="demo-primary" onClick={reset}>Сбросить всё</button>
        </>}>
            Удалятся задания и ответы этой встречи во всех трёх компаниях. Вернутся исходные синтетические данные. Обновление страницы также начинает новый показ.
        </Modal>}
    </>;
}
