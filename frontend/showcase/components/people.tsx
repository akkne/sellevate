import { useState } from "react";
import { Modal } from "@/shared/components/modal";
import { Icon } from "@/shared/components/icon";
import { activityTitle, courseName } from "../course";
import { activityNames, type Attempt, type Person, type Period } from "../domain";
import { lessonProgress, lowest, series, summarize } from "../metrics";
import { destination, useCheckpoint, useSession } from "../session";
import { dateTime, startOfPeriod } from "../time";
import { Back, Empty, Heading, PeriodPicker, PersonLabel, Score, Search, normalized } from "./common";
import { MyTasks } from "./assignments";
import { SkillChart } from "./dashboard";
import { Portrait } from "./portrait";
import { Trend } from "./trend";

function DirectoryEntry({ person }: { person: Person }) {
    const { workspace, go } = useSession();
    const row = summarize(person, workspace.attempts);
    return <button className="flex w-full items-center gap-2 rounded-xl py-3 text-left hover:bg-surface-3" onClick={() => go({ page: "team", member: person.id })}>
        <span className="min-w-0 flex-1"><PersonLabel person={person} hint={person.title} size={35} /></span>
        <Score score={row.score} /><Icon name="chevron-right" size={15} className="text-ink-secondary" />
    </button>;
}

export function People() {
    const { workspace: { company, people }, setupTask } = useSession();
    const [query, change] = useState("");
    const results = people.filter(p => normalized(`${p.name} ${p.title}`).includes(normalized(query)));
    return <>
        <Heading title="Моя команда" note={`${company.name}. В отделе 25 человек`}>
            <button className="demo-primary" onClick={() => setupTask()}><Icon name="plus" size={17}/>Новое задание</button>
        </Heading>
        <div className="flex flex-wrap items-center justify-between gap-3">
            <div><h2 className="demo-title">Структура компании</h2>
                <p className="demo-note mt-1">Средняя оценка тренировок за три месяца. Найдено {results.length} из 25</p></div>
            <Search label="Имя или должность" value={query} onChange={change}/>
        </div>
        {results.some(p => p.squad === null) && <section className="team-panel">
            <h2 className="demo-title">Руководство и обучение</h2>
            <div className="mt-1 grid gap-x-8 sm:grid-cols-2">{results.filter(p => p.squad === null).map(p => <DirectoryEntry key={p.id} person={p}/>)}</div>
            <p className="demo-note">Руководители трёх групп подчиняются руководителю отдела продаж. Специалист по обучению отвечает за адаптацию уроков и проверку знаний.</p>
        </section>}
        <div className="grid items-start gap-4 md:grid-cols-2 xl:grid-cols-3">
            {company.groups.map(([name, responsibility], i) => {
                const members = results.filter(p => p.squad === i);
                return members.length > 0 && <section className="team-panel px-4!" key={name}>
                    <h2 className="demo-title">{name}</h2><p className="demo-note mt-2 sm:min-h-14">{responsibility}</p>
                    <div className="mt-2 divide-y divide-line border-t border-line">
                        {members.map(p => <DirectoryEntry key={p.id} person={p}/>)}
                    </div>
                </section>;
            })}
        </div>
        {!results.length && <Empty text="В команде нет совпадений. Попробуйте другое имя."/>}
    </>;
}


function Journal({ attempts }: { attempts: Attempt[] }) {
    const { workspace, go, actor } = useSession();
    const [filter, setFilter] = useState("");
    const [page, setPage] = useState<number | null>(null);
    const list = attempts.filter(a => !filter || a.kind === filter);
    const perPage = 7;
    const pages = Math.max(1, Math.ceil(list.length / perPage));

    function select() {
        return <select className="demo-input w-auto!" aria-label="Вид занятия" value={filter}
            onChange={event => { setFilter(event.target.value); if (page !== null) setPage(0); }}>
            <option value="">Все занятия</option>
            <option value="call">Тренировки</option>
            <option value="lesson">Уроки</option>
            <option value="exam">Экзамены</option>
        </select>;
    }

    function rows(offset: number, limit: number) {
        if (!list.length) return <Empty icon="book" text="За этот период таких занятий нет."/>;
        return <ol className="journal-list">{list.slice(offset, offset + limit).map((item, i) => {
            const title = activityTitle(workspace.company, item);
            const details = <>
                <span className={`journal-mark mark-${item.kind}`}>
                    <Icon name={item.kind === "lesson" ? "book" : item.kind === "exam" ? "trophy" : item.channel === "chat" ? "message" : "phone"} size={18}/>
                </span>
                <span className="min-w-0 flex-1">
                    <b className="block text-sm leading-snug">{title}</b>
                    <span className="mt-1 block text-xs text-ink-secondary">{activityNames[item.kind]} · {dateTime(item.at)}</span>
                </span>
                <Score score={item.score}/>
            </>;
            return <li key={i}>
                {item.dialog || actor.id === item.memberId ? <button className="journal-row"
                    aria-label={`${item.dialog ? "Разбор" : "Повторить"}, ${title}, ${dateTime(item.at)}, ${item.score}%`}
                    onClick={() => go(item.dialog ? { page: "reviews", review: item } : destination({ kind: item.kind, index: item.index }))}>
                    {details}<Icon name="chevron-right" size={15}/>
                </button> : <div className="journal-row">{details}</div>}
            </li>;
        })}</ol>;
    }

    return <section className="demo-panel journal">
        <header className="flex flex-wrap items-center justify-between gap-2">
            <h2 className="demo-title">История обучения</h2>{select()}
        </header>
        {rows(0, 4)}
        {list.length > 4 && <button className="demo-link" onClick={() => setPage(0)}>
            Вся история <span className="count-badge">{list.length}</span><Icon name="arrow-right" size={16}/>
        </button>}
        {page !== null && <Modal open onClose={() => setPage(null)} title="История обучения"
            footer={<div className="flex w-full items-center justify-between">
                <button aria-label="Предыдущая страница" className="demo-control aria-disabled:opacity-40"
                    aria-disabled={page === 0} onClick={() => setPage(Math.max(0, page - 1))}>
                    <Icon name="chevron-left" size={18}/></button>
                <span className="demo-note" aria-live="polite">{page + 1} из {pages}</span>
                <button aria-label="Следующая страница" className="demo-control aria-disabled:opacity-40"
                    aria-disabled={page + 1 === pages} onClick={() => setPage(Math.min(pages - 1, page + 1))}><Icon name="chevron-right" size={18}/></button>
            </div>}>
            {select()}{rows(page * perPage, perPage)}
        </Modal>}
    </section>;
}

export function Profile() {
    const { workspace, route, actor, go, now, setupTask, as } = useSession();
    const [period, setPeriod] = useCheckpoint<Period>(`progress/${route.member ?? actor.id}`, "quarter");
    const target = route.member ? workspace.people.find(p => p.id === route.member) : actor;
    if (!target) return <Empty text="Участник не найден в этой компании."/>;
    const all = workspace.attempts.filter(a => a.memberId === target.id);
    const { calls, score, attempts, skills: values } = summarize(target, all.filter(a => a.at >= startOfPeriod(now, period)));
    const completed = lessonProgress(all);
    const weak = lowest(values);
    const own = actor === target;
    const train = (index: number) => own ? go(destination({ kind: "call", index })) : setupTask({ kind: "call", index }, target);
    return <>
        {route.member && <Back onClick={() => go({ page: "team" })}>К команде</Back>}
        <Heading title={route.member ? "Прогресс сотрудника" : "Мой прогресс"}>
            <PeriodPicker value={period} change={setPeriod}/>
            {route.member && !own && <button className="demo-control" onClick={() => as(target)}>Войти в роль</button>}
            {route.member && target.role === "rep" && <button className="demo-primary"
                onClick={() => setupTask({ kind: "call", index: weak ?? 0 }, target)}>Назначить задание</button>}
        </Heading>
        <div className="analytics-layout">
            <Trend data={{ trend: series(calls, now, period, true), average: score }} key={period}/>
            <SkillChart values={values} heading="Навыки в разговоре" label={own ? "Тренироваться" : "Назначить тренировку"}
                action={own || target.role === "rep" ? train : undefined}/>
            <Journal attempts={attempts} />
            <div className="profile-actions">
                <section className="demo-panel course-snapshot">
                    <div className="flex items-center gap-3">
                        <Portrait person={target} size={48}/>
                        <div className="min-w-0 flex-1">
                            <h2 className="demo-title">{target.name}</h2><p className="demo-note mt-1">{target.title}</p>
                        </div>
                        {own && <button className="circle-action" aria-label="К курсу" onClick={() => go({ page: "course" })}>
                            <Icon name="arrow-up" size={18}/></button>}
                    </div>
                    <div className="mt-4 flex flex-wrap items-center justify-between gap-2 text-sm font-bold">
                        <span>{courseName}</span><span>{completed.size} из 20</span>
                    </div>
                    <div className="course-track" role="progressbar" aria-label="Завершённые уроки" aria-valuenow={completed.size} aria-valuemax={20}>
                        {Array.from({ length: 20 }, (_, i) => <i key={i} className={completed.has(i) ? "done" : ""}/>)}
                    </div>
                </section>
                {own && target.role === "rep" ? <MyTasks compact/> : <section className="demo-panel suggestion">
                    <p className="demo-note">Рекомендуемая тренировка</p>
                    <h2 className="demo-title mt-2">{workspace.company.scenarios[weak ?? 0].title}</h2>
                    <p className="mt-2 text-sm">{workspace.company.scenarios[weak ?? 0].goal}</p>
                    {(own || target.role === "rep") && <button className="demo-link mt-2" onClick={() => train(weak ?? 0)}>
                        {own ? "Выбрать формат" : "Назначить"}<Icon name="arrow-right" size={16}/></button>}
                </section>}
            </div>
        </div>
    </>;
}
