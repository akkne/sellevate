import { Wordmark } from "@/shared/components/wordmark";
import { Icon } from "@/shared/components/icon";
import { percent, type Summary } from "../metrics";
import { passingScore, skills } from "../domain";
import { useSession } from "../session";
import { reportCsv, reportHeaders, reportNotes, reportRows } from "../report";
import { longDate } from "../time";
import { Back, CompanyMark } from "./common";
import { Synthetic } from "./navigation";

export function Report({ data, team }: { data: Summary; team: string }) {
    const { workspace: { company }, go, setupTask } = useSession();
    const weak = data.weak;
    const support = weak === null ? [] : data.people.filter(row => (row.skills[weak] ?? 100) < passingScore)
        .sort((a, b) => a.skills[weak]! - b.skills[weak]!);
    const scenario = company.scenarios[weak ?? 0];
    const csv = () => {
        const url = URL.createObjectURL(new Blob([reportCsv(data, company, team)], { type: "text/csv;charset=utf-8" }));
        const a = document.createElement("a");
        a.href = url;
        a.download = `Sellevate-${company.id}-синтетические-данные.csv`;
        a.click();
        window.setTimeout(() => URL.revokeObjectURL(url), 1000);
    };
    return <>
        <nav className="flex flex-wrap items-center justify-between gap-2 print:hidden">
            <Back onClick={() => go({ page: "overview" })}>К аналитике</Back>
            <div className="flex flex-wrap gap-2">
                <button className="demo-control" onClick={csv}>Скачать CSV</button>
                <button className="demo-primary" onClick={() => window.print()}>Печать или PDF</button>
            </div>
        </nav>
        <article className="report-sheet team-panel space-y-5 print:space-y-3 print:border-0 print:p-0">
            <div className="flex flex-wrap items-center justify-between gap-2"><Wordmark size={22} /><Synthetic/></div>
            <div className="flex items-center gap-3">
                <CompanyMark company={company} size={48}/>
                <div><h1 className="screen-title">{company.name} · {team}</h1>
                    <p className="demo-note">{longDate(data.from)} – {longDate(data.now)}</p></div>
            </div>
            <section className="space-y-2 border-y border-line py-4 text-sm text-ink-2 print:py-2 print:text-xs">
                <h2 className="demo-title">Отчёт руководителя</h2>
                <p>Практиковались {data.trained} из {data.people.length}. Тренировок — {data.calls.length}. Средняя оценка по всем попыткам — <strong>{percent(data.average)}</strong> при цели 80%. У каждого разговора одинаковый вес.</p>
                {weak !== null && <p>Самая низкая оценка — «{skills[weak]}» ({percent(data.skills[weak])}). Ниже цели — {support.length} из {data.people.filter(row => row.skills[weak] !== null).length} с попытками.
                    {" "}Для практики подойдёт сценарий «{scenario.title}». {scenario.goal}</p>}
                {weak !== null && support.length > 0 && <button className="demo-link print:hidden!" onClick={() => setupTask({ kind: "call", index: weak }, support[0]?.person)}>
                    Назначить тренировку <Icon name="arrow-right" size={16}/>
                </button>}
            </section>
            <div className="overflow-x-auto print:overflow-visible">
                <table className="w-full text-center text-xs tabular-nums">
                    <caption className="sr-only">Результаты сотрудников отдела продаж</caption>
                    <thead><tr>{reportHeaders.map(h => <th scope="col" key={h} className="px-1.5 py-2 font-bold whitespace-nowrap first:text-left print:px-0.5">{h}</th>)}</tr></thead>
                    <tbody>{reportRows(data).map(row => <tr key={row[0]} className="border-t border-line">
                        {row.map((cell, i) => <td key={i} className="px-1 py-2 whitespace-nowrap first:text-left first:font-semibold print:py-1">{cell}</td>)}
                    </tr>)}</tbody>
                </table>
            </div>
            <p className="demo-note print:text-[10px]">{reportNotes} Учебные данные вымышленной компании. Оценки не отражают коммерческие результаты.</p>
        </article>
    </>;
}
