import { useState } from "react";
import { Icon } from "@/shared/components/icon";
import { Modal } from "@/shared/components/modal";
import { activityTitle, lessons } from "../course";
import { activityNames, type Activity, type Assignment, type Person } from "../domain";
import { assignmentStatus, percent } from "../metrics";
import { destination, useSession } from "../session";
import { day, longDate, shortDate } from "../time";
import { Empty, Field, Heading, PersonLabel } from "./common";
import { materialRoute, playbooks, relatedScript } from "../knowledge";
import { Contact } from "./portrait";
import { Channels } from "./reply";

const kinds = ["call", "lesson", "exam"] as const;

export function IssueTask({ activity, person, close }: { activity?: Activity; person?: Person; close: () => void }) {
    const { workspace: { company, people }, assign, now } = useSession();
    const [item, setItem] = useState<Activity>(activity ?? { kind: "call", index: 0 });
    const [assignee, setAssignee] = useState(person?.id ?? people[3].id);
    const [days, setDays] = useState(3);
    const [minimum, setMinimum] = useState(80);
    const threshold = item.kind === "lesson" ? 100 : minimum;
    const sales = people.filter(p => p.role === "rep");
    const members = sales.filter(p => assignee === "all" || assignee === p.id || assignee === `group-${p.squad}`);
    const length = item.kind === "lesson" ? lessons.length : item.kind === "exam" ? 5 : company.scenarios.length;
    const due = day(now, days + 1) - 1;
    return <Modal open onClose={close} title="Новое задание" footer={<>
        <button className="demo-control" onClick={close}>Отмена</button>
        <button type="submit" form="issue" className="demo-primary">Назначить</button>
    </>}>
        <form id="issue" className="space-y-4" onSubmit={event => {
            event.preventDefault();
            assign({ ...item, members: members.map(p => p.id), threshold, due });
        }}>
            <div className="flex flex-wrap gap-1.5" role="group" aria-label="Вид задания">
                {kinds.map(kind => <button type="button" className="demo-control aria-pressed:border-ink! aria-pressed:bg-surface-3!"
                    aria-pressed={kind === item.kind} onClick={() => setItem({ kind, index: 0 })} key={kind}>{activityNames[kind]}</button>)}
            </div>
            <Field label="Материал">
                <select className="demo-input" value={item.index} onChange={event => setItem({ ...item, index: Number(event.target.value) })}>
                    {Array.from({ length }, (_, index) => <option value={index} key={index}>
                        {activityTitle(company, { kind: item.kind, index })}
                    </option>)}
                </select>
            </Field>
            <Field label="Кому назначить">
                <select className="demo-input" value={assignee} onChange={event => setAssignee(event.target.value)}>
                    <optgroup label="Команды">
                        <option value="all">Весь отдел продаж</option>
                        {company.groups.map(([name], i) => <option key={i} value={`group-${i}`}>{name}</option>)}
                    </optgroup>
                    <optgroup label="Сотрудники">
                        {sales.map(member => <option key={member.id} value={member.id}>{member.name}</option>)}
                    </optgroup>
                </select>
            </Field>
            <div className="grid gap-3 sm:grid-cols-2">
                <Field label="Срок выполнения">
                    <select className="demo-input" value={days} onChange={event => setDays(Number(event.target.value))}>
                        <option value="1">До конца завтрашнего дня</option><option value="3">3 дня</option>
                        <option value="7">Неделя</option><option value="14">Две недели</option>
                    </select>
                </Field>
                <Field label="Минимальная оценка">
                    <select className="demo-input" value={threshold} disabled={item.kind === "lesson"} onChange={event => setMinimum(Number(event.target.value))}>
                        <option value="80">80%</option><option value="100">100%</option>
                    </select>
                </Field>
            </div>
            <p className="rounded-xl bg-surface-3 p-3 text-sm">Получателей — {members.length}. Срок до конца дня {longDate(due)}. Зачтётся лучшая попытка после назначения. Уведомления за пределы демо не отправляются.</p>
        </form>
    </Modal>;
}

function StaffTask({ task }: { task: Assignment }) {
    const { workspace: { company, people, attempts }, now, as } = useSession();
    const [open, toggle] = useState(false);
    const members = people.filter(p => task.members.includes(p.id)).map(person => ({
        person, ...assignmentStatus(task, person.id, attempts, now),
    }));
    const completed = members.filter(status => status.complete).length;
    const overdue = members.filter(status => status.overdue).length;
    const title = activityTitle(company, task);
    return <article className="team-panel">
        <button aria-expanded={open} onClick={() => toggle(!open)}
            className="flex w-full flex-wrap items-center justify-between gap-4 rounded-lg text-left">
            <span className="flex-1 basis-65">
                <span className="demo-note">{activityNames[task.kind]} · до {shortDate(task.due)} · от {task.threshold}%</span>
                <span className="demo-title mt-1.5 block">{title}</span>
                <span className="demo-note mt-2 block">{members.length === 1 ? members[0].person.name : `Получателей — ${members.length}`}
                    {" "}· Автор — {people.find(p => p.id === task.author)?.name}</span>
            </span>
            <span className="min-w-38">
                <strong className="text-sm">Выполнено {completed} из {members.length}</strong>
                <progress aria-label={`Выполнено, ${title}`} max={members.length} value={completed} className="demo-track my-2 block [--bar:var(--success)]"/>
                <span className="demo-note">{overdue > 0 ? `Просрочено — ${overdue}` : open ? "Скрыть результаты" : "Результаты по людям"}</span>
            </span>
            <Icon name={open ? "chevron-up" : "chevron-down"} size={18} />
        </button>
        {open && <div className="mt-4 divide-y divide-line border-t border-line">
            {members.map(({ person, best, label }) => <div key={person.id} className="flex flex-wrap items-center justify-between gap-3 py-3">
                <PersonLabel person={person} hint={`${label} · Лучший результат ${percent(best)}`} />
                <button className="demo-control" aria-label={`Открыть задания, ${person.name}`}
                    onClick={() => as(person, { page: "tasks" })}>Войти в роль <Icon name="arrow-right" size={16}/></button>
            </div>)}
        </div>}
    </article>;
}

export function MyTasks({ compact = false }: { compact?: boolean }) {
    const { actor, workspace: { company, assignments, attempts, people }, now, go } = useSession();
    const [tab, select] = useState<"active" | "done" | "all">("active");
    const list = assignments.filter(a => a.members.includes(actor.id)).map(task =>
        ({ task, status: assignmentStatus(task, actor.id, attempts, now) }));
    const current = list.filter(entry => !entry.status.complete);
    const completed = list.filter(entry => entry.status.complete);
    const shown = compact ? (current.length ? current : completed).slice(0, 1)
        : tab === "all" ? list : tab === "done" ? completed : current;
    if (!list.length) return <section className="demo-panel">
        <p className="demo-note">Все задания выполнены. Выберите тренировку самостоятельно.</p>
        <button className="demo-link" onClick={() => go({ page: "practice" })}>К практике <Icon name="arrow-right" size={16}/></button>
    </section>;
    const main = shown[0]?.task;
    const script = relatedScript(company, main?.kind === "call" ? main.index : 0);
    const book = playbooks[company.id][script];
    return <>
        {!compact && <div className="period-picker w-fit!" role="group" aria-label="Статус задания">
            <button aria-pressed={tab === "active"} onClick={() => select("active")}>Активные · {current.length}</button>
            <button aria-pressed={tab === "done"} onClick={() => select("done")}>Завершённые · {completed.length}</button>
            <button aria-pressed={tab === "all"} onClick={() => select("all")}>Все · {list.length}</button>
        </div>}
        {!shown.length && <Empty icon="target" text={tab === "active" ? "Активных заданий нет. Можно выбрать тренировку в разделе «Практика»." : "Завершённых заданий пока нет."}/>}
        <div className={compact ? "compact-task" : "assignment-strip tasks-layout"}>{shown.map(({ task, status }) => {
            const scenario = task.kind === "call" ? company.scenarios[task.index] : null;
            const author = people.find(p => p.id === task.author)!;
            const count = attempts.filter(item => item.memberId === actor.id && item.index === task.index &&
                item.kind === task.kind && item.at >= task.created).length;
            return <article className={`assignment-card demo-assignment ${status.overdue ? "under-threshold" : ""}`} key={task.id}>
                <header className="assignment-card-head">
                    <span className="task-eyebrow">{status.complete ? status.label : status.best !== null ? "Повторить задание" : "Активное задание"}</span>
                    <span className="task-date"><Icon name="clock" size={14}/>{status.overdue ? "Просрочено" : "До"} {shortDate(task.due)}</span>
                </header>
                <div className="task-intro">
                    {scenario && <Contact company={company.id} index={task.index} size={compact ? 46 : 62}/>}
                    <div className="min-w-0">
                        <h2 className="assignment-card-title">{activityTitle(company, task)}</h2>
                        <p>{scenario ? scenario.partner.replace(" · ", ", ") : activityNames[task.kind]}</p>
                    </div>
                </div>
                {!compact && <>
                    {scenario && <p className="assignment-card-goal">{scenario.goal}</p>}
                    <p className="assignment-card-bar"><Icon name="target" size={16}/>Для зачёта нужна оценка от {task.threshold}%</p>
                    {count > 0 && <p className="demo-note">Попыток — {count}. Лучший результат — {percent(status.best)}.</p>}
                    <div className="task-author"><PersonLabel person={author} hint="Автор задания" size={32}/></div>
                </>}
                {scenario ? <Channels index={task.index} short={compact}/> :
                    <button className="demo-primary" onClick={() => go(destination({ kind: task.kind, index: task.index }))}>
                        {status.best === null ? "Начать" : "Пройти ещё раз"} <Icon name="arrow-right" size={16}/>
                    </button>}
            </article>;
        })}
            {shown.length === 1 && !compact && main.kind === "call" && book && <aside className="demo-panel task-prep">
                <h2 className="demo-title">Перед тренировкой</h2>
                <p className="mt-3 text-sm text-ink-secondary">{company.scenarios[main.index].situation}</p>
                <div className="kb-links">
                    <button className="kb-reference" onClick={() => go(materialRoute(2, script))}>
                        <Icon name="message" size={18}/><span><small>Скрипт продаж</small>{book.title}</span><Icon name="arrow-right" size={16}/>
                    </button>
                    <button className="kb-reference" onClick={() => go(materialRoute(1, book.related[1]))}>
                        <Icon name="book" size={18}/><span><small>Инструкция</small>{company.guides[book.related[1]][0]}</span><Icon name="arrow-right" size={16}/>
                    </button>
                    <button className="kb-reference" onClick={() => go(materialRoute(3, book.related[2]))}>
                        <Icon name="compass" size={18}/><span><small>Правило общения</small>{company.rules[book.related[2]][0]}</span><Icon name="arrow-right" size={16}/>
                    </button>
                </div>
            </aside>}
        </div>
    </>;
}

export function Assignments() {
    const { workspace, actor, setupTask } = useSession();
    const staff = actor.role !== "rep";
    return <>
        <Heading title={staff ? "Задания команды" : "Мои задания"}
            note={staff ? "Откройте задание, чтобы увидеть результат каждого участника." : undefined}>
            {staff && <button className="demo-primary" onClick={() => setupTask()}><Icon name="plus" size={18}/>Новое задание</button>}
        </Heading>
        {staff ? workspace.assignments.map(task => <StaffTask key={task.id} task={task}/>) : <MyTasks />}
    </>;
}
