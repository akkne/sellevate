import { useLayoutEffect, useState } from "react";
import { Icon, type IconName } from "@/shared/components/icon";
import { Modal } from "@/shared/components/modal";
import { Wordmark } from "@/shared/components/wordmark";
import { companies } from "../data/organizations";
import { type Role, type Person } from "../domain";
import { startPage, type Section, useSession } from "../session";
import { Portrait } from "./portrait";
import { CompanyMark, Empty, PersonLabel, Search, normalized } from "./common";

const navigation: Record<Section, [string, IconName]> = {
    overview: ["Аналитика", "grid"], team: ["Моя команда", "users"], tasks: ["Задания", "target"],
    course: ["Обучение", "book"], practice: ["Практика", "phone"], library: ["База знаний", "layers"],
    reviews: ["Разборы", "message"], personal: ["Мой прогресс", "grid"],
};

const byRole: Record<Role, Section[]> = {
    director: ["overview", "team", "tasks", "course", "practice", "library", "reviews", "personal"],
    coach: ["course", "tasks", "team", "library", "practice", "reviews", "personal"],
    rep: ["personal", "tasks", "practice", "course", "library", "reviews"],
};

type Dialog = "company" | "actor" | "people" | "menu" | "settings" | "reset" | null;

function ActorDialog({ all, close, expand }: { all: boolean; close: () => void; expand: () => void }) {
    const { workspace: { people, company }, actor, as } = useSession();
    const [query, setQuery] = useState("");
    const list = all ? people.filter(p => p.role === "rep" && normalized(p.name).includes(normalized(query)))
        : [people[0], people[1], actor.role === "rep" ? actor : people[3]];
    function caption(p: Person) {
        if (all) return `${p.title}, ${company.groups[p.squad!][0]}`;
        return p.role === "director" ? "Руководитель отдела продаж" : p.role === "coach" ? "Специалист по обучению" : `Сотрудник отдела продаж, ${p.title.toLowerCase()}`;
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
    const { actor, workspace: { company }, route, go, meeting } = useSession();
    const [dialog, setDialog] = useState<Dialog>(null);
    const [dark, setDark] = useState(meeting.data.dark);
    const role = actor.role === "director" ? "Руководитель" : actor.role === "coach" ? "Специалист по обучению" : "Сотрудник";
    const close = () => setDialog(null);
    const items = byRole[actor.role];
    useLayoutEffect(() => {
        if (dark) document.documentElement.dataset.theme = "dark";
        else document.documentElement.removeAttribute("data-theme");
        meeting.theme(dark);
    }, [dark, meeting]);

    function links(compact = false) {
        return (compact ? items.slice(0, 3) : items).map((page, index) => {
            const [label, icon] = navigation[page];
            return <div key={page} className={compact ? "min-w-0 flex-1" : ""}>
                {!compact && index === 3 && <hr className="mx-3 my-4 border-line" />}
                <button aria-current={page === route.page ? "page" : undefined} onClick={() => { go({ page }); close(); }}
                    className={compact ? "mobile-section" : "nav-section"}>
                    <span><Icon name={icon} size={compact ? 20 : 17}/></span>{label}
                </button>
            </div>;
        });
    }

    const controls = <div className="mt-auto space-y-1">
        <button className="nav-section" onClick={() => setDark(!dark)}>
            <span><Icon name={dark ? "sun" : "moon"} size={17} /></span>{dark ? "Светлая тема" : "Тёмная тема"}
        </button>
        <button className="nav-section" aria-haspopup="dialog" onClick={() => setDialog("settings")}>
            <span><Icon name="settings" size={17}/></span>Настройки демо
        </button>
    </div>;

    return <>
        <header className="demo-topbar print:hidden">
            <button type="button" className="demo-home" aria-label="Sellevate, на главную" onClick={() => go({ page: startPage(actor.role) })}>
                <Wordmark size={29}/>
            </button>
            <div className="topbar-inner">
                <button className="switch-company" aria-label={`Сменить компанию, ${company.name}`}
                    aria-haspopup="dialog" onClick={() => setDialog("company")}>
                    <CompanyMark company={company} size={32} />
                    <span>{company.name}</span>
                    <Icon name="chevron-down" size={16}/>
                </button>
                <button className="demo-tour" onClick={startTour} aria-label={touring ? "Завершить экскурсию" : "Экскурсия"}>
                    <Icon name="compass" size={18}/><span>{touring ? "Завершить" : "Экскурсия"}</span>
                </button>
                <button className="switch-person" aria-label={`Сменить роль, ${role}, ${actor.name}`}
                    aria-haspopup="dialog" onClick={() => setDialog("actor")}>
                    <Portrait person={actor} size={39}/>
                    <span className="switch-name"><b>{actor.name}</b><span>{actor.role === "director" ? "Руководитель отдела" : actor.title}</span></span>
                    <Icon name="chevron-down" size={16}/>
                </button>
            </div>
        </header>
        <aside className="demo-sidebar print:hidden!">
            <nav aria-label="Разделы" className="space-y-1">{links()}</nav>
            {controls}
        </aside>
        {!(route.page === "practice" && route.activity && route.voice !== undefined) &&
            <nav aria-label="Быстрый доступ" className="demo-tabs lg:hidden print:hidden">
                {links(true)}
                <button className="mobile-section min-w-0 flex-1" onClick={() => setDialog("menu")}><Icon name="layers" size={20}/>Все разделы</button>
            </nav>}
        {dialog === "menu" && <Modal open title="Все разделы" onClose={close}>
            <nav aria-label="Разделы" className="mb-4 space-y-1">{links()}</nav>{controls}
        </Modal>}
        {dialog === "company" && <CompanyDialog close={close} />}
        {(dialog === "actor" || dialog === "people") && <ActorDialog all={dialog === "people"} close={close} expand={() => setDialog("people")} />}
        {dialog === "settings" && <Modal open size="sm" title="Настройки демо" onClose={close}>
            <div className="space-y-4 text-sm">
                <Synthetic/>
                <p>Компании, сотрудники и вся история до встречи вымышлены. Демо изолировано от рабочих аккаунтов.</p>
                <p>После обновления страницы встреча продолжится. Через 30 минут бездействия демо вернётся в исходное состояние. За две минуты появится предупреждение.</p>
                <p>Реплики собеседника и разборы готовит Codex Astra. Не вводите данные реальных клиентов.</p>
                <button className="demo-control" onClick={() => setDialog("reset")}>Начать новую встречу</button>
            </div>
        </Modal>}
        {dialog === "reset" && <Modal open size="sm" title="Начать новую встречу?" onClose={close} footer={<>
            <button className="demo-control" onClick={close}>Отмена</button>
            <button className="demo-primary" onClick={reset}>Начать заново</button>
        </>}>
            Демо удалит только задания, черновики и ответы этой встречи во всех трёх компаниях.
        </Modal>}
    </>;
}
