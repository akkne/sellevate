import { useState } from "react";
import { Icon } from "@/shared/components/icon";
import { useSession } from "../session";
import { passingScore, skills, type Period } from "../domain";
import { analytics, percent, type Summary } from "../metrics";
import { shortDate } from "../time";
import { Heading, PeriodPicker, PersonLabel, Score, Search, normalized } from "./common";
import { Trend } from "./trend";
import { Report } from "./report";

export function SkillBars({ values }: { values: (number | null)[] }) {
    return <div className="space-y-4">{skills.map((skill, i) => {
        const value = values[i];
        return <div key={skill}>
            <div className="mb-1.5 flex justify-between gap-2 text-sm"><span>{skill}</span>
                <strong className="tabular-nums">{percent(value)}</strong></div>
            {value !== null ? <progress aria-label={skill} max={100} value={value}
                className={`demo-track block ${value >= 80 ? "[--bar:var(--success)]" : value >= 65 ? "[--bar:var(--team-ink)]" : "[--bar:var(--amber)]"}`} />
                : <div className="h-2 rounded-full bg-bg-2" />}
        </div>;
    })}</div>;
}

function SkillsPanel({ data }: { data: Summary }) {
    const { setupTask } = useSession();
    const weak = data.weak;
    const target = weak === null ? undefined : [...data.people]
        .sort((a, b) => (a.skills[weak] ?? 101) - (b.skills[weak] ?? 101))[0];
    return <section className="team-panel flex flex-col gap-5">
        <h2 className="demo-title">Навыки команды</h2>
        <SkillBars values={data.skills}/>
        {weak !== null && <div className="mt-auto border-t border-line pt-3">
            <p className="demo-note">{data.skills[weak]! < passingScore ? "Стоит отработать" : "Для закрепления"} «{skills[weak]}»</p>
            <button className="demo-link text-ink!" onClick={() => setupTask({ kind: "call", index: weak }, target?.person)}>
                Назначить тренировку <Icon name="arrow-right" size={16}/>
            </button>
        </div>}
    </section>;
}

export function Metrics({ data }: { data: Summary }) {
    const items = [
        ["Практиковались", `${data.trained} из ${data.people.length}`],
        ["Тренировок", data.calls.length],
        ["Попыток в уроках", data.lessons.length],
        ["Успешных попыток на экзамене", data.exams.length ? `${data.exams.filter(a => a.score >= passingScore).length} из ${data.exams.length}` : "—"],
    ];
    return <dl className="grid grid-cols-2 gap-y-4 rounded-[18px] border border-line bg-surface py-4 sm:grid-cols-4 print:py-2">
        {items.map(([label, amount]) => <div key={label} className="min-w-0 border-line px-4 even:border-l sm:border-l sm:px-5 sm:first:border-0">
            <dt className="demo-note">{label}</dt>
            <dd className="mt-1 text-2xl leading-tight font-extrabold tracking-tight tabular-nums">{amount}</dd>
        </div>)}
    </dl>;
}

function Heatmap({ data }: { data: Summary }) {
    const { go } = useSession();
    const [query, change] = useState("");
    const [order, sort] = useState("score");
    const rows = data.people.filter(row => normalized(row.person.name).includes(normalized(query)))
        .sort((a, b) => order === "name" ? a.person.name.localeCompare(b.person.name, "ru")
            : order === "high" ? (b.score ?? -1) - (a.score ?? -1) : (a.score ?? 101) - (b.score ?? 101));
    return <section className="team-panel space-y-4">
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
    const { workspace, now, go, route } = useSession();
    const [period, setPeriod] = useState<Period>("quarter");
    const [squad, setSquad] = useState<number | null>(null);
    const data = analytics(workspace, period, squad, now);
    if (route.report) return <Report data={data} team={squad === null ? "Отдел продаж" : workspace.company.groups[squad][0]}/>;
    return <>
        <Heading title="Аналитика команды" note={`${shortDate(data.from)} – ${shortDate(now)} · В отчёте — ${data.people.length} ${data.people.length === 23 ? "продавца" : "продавцов"}`}>
            <PeriodPicker value={period} change={setPeriod}/>
            <select className="demo-input w-auto! max-w-48" aria-label="Группа продаж" value={squad ?? ""}
                onChange={event => setSquad(event.target.value === "" ? null : Number(event.target.value))}>
                <option value="">Все группы</option>
                {workspace.company.groups.map(([name], i) => <option value={i} key={name}>{name}</option>)}
            </select>
            <button className="demo-primary" onClick={() => go({ page: "overview", report: true })}><Icon name="folder" size={17}/>Отчёт</button>
        </Heading>
        <div className="grid min-w-0 gap-4 md:grid-cols-[minmax(0,1.8fr)_minmax(16rem,1fr)]">
            <Trend data={data} key={`${period}-${squad}`}/><SkillsPanel data={data}/>
        </div>
        <Metrics data={data}/>
        <Heatmap data={data}/>
    </>;
}
