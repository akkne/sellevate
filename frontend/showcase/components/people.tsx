import { useState } from "react";
import { Icon } from "@/shared/components/icon";
import { activityTitle, courseName } from "../course";
import { activityNames, skills, type Attempt, type Person } from "../domain";
import { lessonProgress, lowest, series, summarize } from "../metrics";
import { destination, useSession } from "../session";
import { dateTime, shortDate, startOfPeriod } from "../time";
import { Back, Empty, Heading, PersonLabel, Score, Search, normalized } from "./common";
import { MyTasks } from "./assignments";
import { SkillBars } from "./dashboard";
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
        <header className="relative isolate overflow-hidden rounded-[24px] bg-team-court text-white">
            <div className="absolute inset-0 -z-10 bg-[url('/team/huddle.webp')] bg-cover bg-center"/>
            <div className="absolute inset-0 -z-10 bg-linear-to-r from-team-court/95 via-team-court/65 to-transparent sm:via-transparent" />
            <div className="flex min-h-54 flex-col items-start justify-between gap-5 p-6 sm:min-h-64 sm:p-8">
                <p className="flex items-center gap-2 text-sm font-bold">
                    <span className="grid size-7 place-items-center rounded-lg bg-primary text-on-primary"><Icon name="briefcase" size={16}/></span>
                    {company.name} · 25 сотрудников
                </p>
                <h1 className="max-w-60 text-[3.55rem] leading-[.9] font-extrabold tracking-[-.05em]">Моя команда</h1>
                <button className="demo-primary rounded-full!" onClick={() => setupTask()}><Icon name="plus" size={17}/>Новое задание</button>
            </div>
        </header>
        <div className="flex flex-wrap items-center justify-between gap-3">
            <div><h2 className="demo-title">Структура компании</h2>
                <p className="demo-note mt-1">Средняя оценка тренировок за три месяца · Найдено {results.length} из 25</p></div>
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
    const [count, setCount] = useState(10);
    const list = attempts.filter(a => !filter || a.kind === filter);
    return <section className="team-panel">
        <div className="mb-3 flex flex-wrap items-center justify-between gap-3">
            <h2 className="demo-title">История обучения</h2>
            <select className="demo-input w-auto!" aria-label="Вид занятия" value={filter}
                onChange={event => { setFilter(event.target.value); setCount(10); }}>
                <option value="">Все занятия</option>
                <option value="call">Тренировки</option>
                <option value="lesson">Уроки</option>
                <option value="exam">Экзамены</option>
            </select>
        </div>
        <ol className="divide-y divide-line">{list.slice(0, count).map((item, i) => <li key={i} className="flex flex-wrap items-center gap-3 py-3">
            <div className="min-w-0 flex-1 basis-45">
                <p className="demo-note">{dateTime(item.at)} · {activityNames[item.kind]}{item.live ? " · Эта встреча" : ""}</p>
                <p className="mt-1 text-sm font-bold">{activityTitle(workspace.company, item)}</p>
            </div>
            {item.dialog ? <button className="demo-link" onClick={() => go({ page: "reviews", review: item })}>Разбор</button>
                : actor.id === item.memberId && <button className="demo-link" onClick={() => go(destination({ kind: item.kind, index: item.index }))}>Повторить</button>}
            <Score score={item.score}/>
        </li>)}</ol>
        {!list.length && <Empty text="Попыток такого типа пока нет." icon="book" />}
        {list.length > count && <button className="demo-control mt-4" onClick={() => setCount(n => n + 15)}>
            Показать ещё · Осталось {list.length - count}
        </button>}
    </section>;
}

export function Profile() {
    const { workspace, route, actor, go, now, setupTask, as } = useSession();
    const target = route.member ? workspace.people.find(p => p.id === route.member) : actor;
    if (!target) return <Empty text="Участник не найден в этой компании."/>;
    const { calls, score, attempts, skills: values } = summarize(target, workspace.attempts);
    const completed = lessonProgress(attempts);
    const weak = lowest(values);
    const squad = target.squad === null ? "" : ` · ${workspace.company.groups[target.squad][0]}`;
    return <>
        {route.member && <Back onClick={() => go({ page: "team" })}>К команде</Back>}
        <Heading title={route.member ? target.name : "Мой прогресс"} note={`${route.member ? "" : target.name + " · "}${target.title}${squad}`}>
            {route.member && actor !== target && <button className="demo-control" onClick={() => as(target)}>Войти в роль</button>}
            {route.member && target.role === "rep" && <button className="demo-primary"
                onClick={() => setupTask({ kind: "call", index: weak ?? 0 }, target)}>Назначить задание</button>}
        </Heading>
        <div className="grid gap-4 md:grid-cols-[minmax(0,1.5fr)_minmax(16rem,1fr)]">
            <Trend data={{ trend: series(calls, now, "quarter"), average: score }}/>
            <section className="team-panel space-y-4">
                <h2 className="demo-title">Навыки в разговоре</h2>
                <SkillBars values={values} />
                <p className="demo-note">Тренировок — {calls.length} с {shortDate(startOfPeriod(now, "quarter"))}. {weak !== null ? `Стоит повторить «${skills[weak]}».` : ""}</p>
                {actor === target && <button className="demo-primary" onClick={() => go(destination({ kind: "call", index: weak ?? 0 }))}>Тренироваться</button>}
            </section>
        </div>
        <div className="grid gap-4 sm:grid-cols-2">
            <section className="team-panel">
                <h2 className="demo-title">{courseName}</h2>
                <p className="mt-4 text-3xl font-extrabold tracking-tight">{completed.size} из 20</p>
                <progress aria-label="Завершённые уроки" className="demo-track my-2" value={completed.size} max={20}/>
                <p className="demo-note">Уроки с результатом 100% · Экзаменов сдано {new Set(attempts.filter(a => a.kind === "exam" && a.score >= 80).map(a => a.index)).size} из 5</p>
                {actor === target && <button className="demo-link mt-2" onClick={() => go({ page: "course" })}>К курсу <Icon name="arrow-right" size={16}/></button>}
            </section>
            {actor === target && target.role === "rep" ? <section className="team-panel">
                <h2 className="mb-2 text-sm font-bold text-ink-secondary">Последнее задание</h2><MyTasks compact/>
            </section> : <section className="team-panel">
                <h2 className="demo-title">Рекомендация для практики</h2>
                <p className="mt-3 text-base font-semibold">{workspace.company.scenarios[weak ?? 0].title}</p>
                <p className="demo-note mt-1">{workspace.company.scenarios[weak ?? 0].goal}</p>
            </section>}
        </div>
        <Journal attempts={attempts} />
    </>;
}
