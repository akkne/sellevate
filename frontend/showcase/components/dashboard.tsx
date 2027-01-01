import { useId, useState } from "react";
import { Icon } from "@/shared/components/icon";
import { useCheckpoint, useSession } from "../session";
import { passingScore, skills, type Period } from "../domain";
import { analytics, percent, type Summary } from "../metrics";
import { Portrait } from "./portrait";
import { Heading, PeriodPicker, PersonLabel, Score, Search, normalized } from "./common";
import { Trend } from "./trend";
import { Report } from "./report";

export function SkillChart({ values, heading, action, label }: {
    values: (number | null)[]; heading: string; label: string; action?: (index: number) => void;
}) {
    const id = useId();
    const [chosen, select] = useState<number | null>(null);
    const weakest = values.findIndex(v => v === Math.min(...values.map(n => n ?? 101)));
    const current = chosen ?? Math.max(0, weakest);
    return <section className="demo-panel skill-card">
        <div className="flex items-center justify-between gap-2">
            <h2 className="demo-title">{heading}</h2>
            {action && <button type="button" className="circle-action" aria-label={`${label}, ${skills[current]}`}
                title={label} onClick={() => action(current)}><Icon name="arrow-up" size={18}/></button>}
        </div>
        <div className="arc-stage">
            <svg viewBox="0 0 310 160" aria-hidden="true">
                <defs><pattern id={id} width="4" height="4" patternUnits="userSpaceOnUse" patternTransform="rotate(35)">
                    <path d="M1 0V4" stroke="var(--ink-secondary)" strokeWidth="1" opacity=".34" />
                </pattern></defs>
                {values.map((value, i) => {
                    const r = 141 - i * 19;
                    const path = `M${155 - r} 149A${r} ${r} 0 0 1 ${155 + r} 149`;
                    return <g key={i} style={{ opacity: chosen !== null && chosen !== i ? .34 : 1 }}>
                        <path d={path} fill="none" stroke={`url(#${id})`} strokeWidth="12" strokeLinecap="round"/>
                        {!!value && <path d={path} pathLength={100} fill="none" stroke={`var(--skill-${"abcd"[i]})`}
                            strokeDasharray={`${value} 100`} strokeWidth="12" strokeLinecap="round"/>}
                    </g>;
                })}
            </svg>
            <div className="arc-detail">
                <b>{percent(values[current])}</b>
                <span>{skills[current]}</span>
            </div>
        </div>
        <div className="skill-labels">
            {skills.map((item, index) => <button key={item} type="button" aria-pressed={chosen === index}
                onClick={() => select(chosen === index ? null : index)}>
                <i style={{ backgroundColor: `var(--skill-${"abcd"[index]})` }}/>
                <span>{item}</span><b>{percent(values[index])}</b>
            </button>)}
        </div>
        {action && <button className="skill-next" onClick={() => action(current)}>{label} <Icon name="arrow-right" size={16}/></button>}
    </section>;
}

export function Metrics({ data }: { data: Summary }) {
    const passed = data.exams.filter(a => a.score >= passingScore);
    const groups = [
        { label: "Практиковались", amount: `${data.trained} из ${data.people.length}`, items: data.calls },
        { label: "Тренировок", amount: data.calls.length, items: data.calls },
        { label: "Попыток в уроках", amount: data.lessons.length, items: data.lessons },
        { label: "Экзамены сданы", amount: data.exams.length ? `${passed.length} из ${data.exams.length}` : "—", items: passed },
    ];
    return <dl className="metric-list">{groups.map(({ label, amount, items }, index) => {
        const counts = Array.from({ length: 10 }, (_, n) =>
            items.filter(a => Math.min(9, Math.floor(10 * (a.at - data.from) / (data.now - data.from || 1))) === n).length);
        const max = Math.max(1, ...counts);
        return <div key={label} className="metric-tile">
            <dt>{label}</dt>
            <dd>{amount}</dd>
            {index === 0 ? <div className="metric-people" aria-hidden="true">{data.people.filter(item => item.calls.length)
                .slice(0, 4).map(row => <Portrait key={row.person.id} person={row.person} size={30}/>)}</div>
            : <div className="metric-spark" aria-hidden="true">{counts.map((n, i) =>
                <i key={i} style={{ height: `${Math.max(7, n / max * 100)}%` }}/>)}</div>}
        </div>;
    })}</dl>;
}

function Heatmap({ data }: { data: Summary }) {
    const { go } = useSession();
    const [query, change] = useState("");
    const [order, sort] = useState("score");
    const rows = data.people.filter(row => normalized(row.person.name).includes(normalized(query)))
        .sort((a, b) => order === "name" ? a.person.name.localeCompare(b.person.name, "ru")
            : order === "high" ? (b.score ?? -1) - (a.score ?? -1) : (a.score ?? 101) - (b.score ?? 101));
    return <section className="team-panel heatmap space-y-4">
        <div className="flex flex-wrap items-center justify-between gap-3">
            <h2 className="demo-title">Карта навыков</h2>
            <div className="flex max-w-full flex-wrap gap-2">
                <Search label="Найти сотрудника" value={query} onChange={change}/>
                <select className="demo-input w-auto!" aria-label="Сортировка сотрудников" value={order} onChange={event => sort(event.target.value)}>
                    <option value="score">Сначала низкие оценки</option>
                    <option value="high">Сначала высокие оценки</option>
                    <option value="name">По имени</option>
                </select>
            </div>
        </div>
        <div className="overflow-x-auto">
            <table className="w-full text-center text-sm">
                <caption className="sr-only">Средние оценки по этапам, в процентах</caption>
                <thead className="text-xs text-ink-secondary"><tr>
                    {["Сотрудник", ...skills, "Средняя"].map(label =>
                        <th key={label} scope="col" className="px-2 pt-1 pb-3 font-semibold whitespace-nowrap first:pl-0 first:text-left">{label}</th>)}
                </tr></thead>
                <tbody className="divide-y divide-line border-t border-line">
                    {rows.map(row => <tr key={row.person.id} className="hover:bg-surface-2">
                        <th scope="row" className="py-2.5 pr-2 text-left whitespace-nowrap">
                            <button onClick={() => go({ page: "team", member: row.person.id })} className="rounded-lg hover:underline">
                                <PersonLabel person={row.person} size={29}/>
                            </button>
                        </th>
                        {row.skills.map((score, i) => <td key={i} className="px-1.5 py-2"><Score score={score}/></td>)}
                        <td className="px-1.5 font-bold tabular-nums">{percent(row.score)}</td>
                    </tr>)}
                </tbody>
            </table>
            {!rows.length && <p className="py-5 text-sm" role="status">Такого сотрудника нет в этой группе.</p>}
        </div>
        <p className="demo-note">Цвет показывает среднюю оценку тренировок по каждому этапу. Красный — ниже 50%, жёлтый — 50–64%, серый — 65–79%, зелёный — от 80%. Прочерк означает, что попыток нет.</p>
    </section>;
}

export function Dashboard() {
    const { workspace, now, go, route, setupTask } = useSession();
    const [period, setPeriod] = useCheckpoint<Period>("period", "quarter");
    const [squad, setSquad] = useCheckpoint<number | null>("squad", null);
    const data = analytics(workspace, period, squad, now);
    if (route.report) return <Report data={data} team={squad === null ? "Отдел продаж" : workspace.company.groups[squad][0]}/>;
    return <>
        <Heading title="Аналитика команды">
            <PeriodPicker value={period} change={setPeriod}/>
            <select className="demo-input w-auto! max-w-48" aria-label="Группа продаж" value={squad ?? ""}
                onChange={event => setSquad(event.target.value === "" ? null : Number(event.target.value))}>
                <option value="">Все группы</option>
                {workspace.company.groups.map(([name], i) => <option value={i} key={name}>{name}</option>)}
            </select>
            <button className="demo-primary" onClick={() => go({ page: "overview", report: true })}><Icon name="folder" size={17}/>Отчёт</button>
        </Heading>
        <Metrics data={data}/>
        <div className="analytics-layout">
            <Trend data={data} key={`${period}-${squad}`}/>
            <SkillChart values={data.skills} heading="Навыки команды" label="Назначить тренировку"
                action={index => setupTask({ kind: "call", index }, [...data.people]
                    .sort((a, b) => (a.skills[index] ?? 101) - (b.skills[index] ?? 101))[0]?.person)}/>
        </div>
        <Heatmap data={data}/>
    </>;
}
