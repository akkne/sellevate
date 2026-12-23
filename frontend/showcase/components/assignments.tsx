import { useState } from "react";
import { Icon } from "@/shared/components/icon";
import { Modal } from "@/shared/components/modal";
import { activityTitle, lessons } from "../course";
import { activityNames, type Activity, type Assignment, type Person } from "../domain";
import { assignmentStatus, percent } from "../metrics";
import { destination, useSession } from "../session";
import { day, longDate, shortDate } from "../time";
import { Empty, Field, Heading, PersonLabel } from "./common";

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
    const { actor, workspace: { company, assignments, attempts }, now, go } = useSession();
    const list = assignments.filter(a => a.members.includes(actor.id)).map(task =>
        ({ task, status: assignmentStatus(task, actor.id, attempts, now) }));
    if (!list.length) return <Empty icon="target" text="Пока нет заданий. Можно выбрать тренировку в разделе «Практика»." />;
    return <div className="space-y-3">{(compact ? list.slice(0, 1) : list).map(({ task, status }) =>
        <article className={compact ? "space-y-2" : "team-panel flex flex-wrap items-center justify-between gap-4"} key={task.id}>
            <div className="min-w-0 flex-1 basis-64">
                <p className={`text-xs font-bold ${status.complete ? "text-positive" : status.overdue ? "text-negative" : "text-ink-secondary"}`}>
                    {status.label} · до {shortDate(task.due)}</p>
                <h3 className="demo-title my-2">{activityTitle(company, task)}</h3>
                <p className="demo-note">{activityNames[task.kind]} · Порог {task.threshold}% · {status.best !== null ? `Лучший результат ${status.best}%` : "Попыток пока нет"}</p>
            </div>
            <button className={status.complete ? "demo-control" : "demo-primary"} onClick={() => go(destination({ kind: task.kind, index: task.index }))}>
                {status.best === null ? "Начать" : "Пройти ещё раз"} <Icon name="arrow-right" size={16}/>
            </button>
        </article>)}</div>;
}

export function Assignments() {
    const { workspace, actor, setupTask } = useSession();
    const staff = actor.role !== "rep";
    return <>
        <Heading title={staff ? "Задания команды" : "Мои задания"}
            note={staff ? "Откройте задание, чтобы увидеть результат каждого участника." : "Учитывается лучшая попытка после назначения."}>
            {staff && <button className="demo-primary" onClick={() => setupTask()}><Icon name="plus" size={18}/>Новое задание</button>}
        </Heading>
        {staff ? workspace.assignments.map(task => <StaffTask key={task.id} task={task}/>) : <MyTasks />}
    </>;
}
