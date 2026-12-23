import { useState } from "react";
import { Icon } from "@/shared/components/icon";
import { activityTitle, blocks } from "../course";
import { passingScore } from "../domain";
import { useSession } from "../session";
import { dateTime } from "../time";
import { Back, Empty, Heading, PersonLabel, Score } from "./common";

export function ExamResults({ close }: { close: () => void }) {
    const { workspace: { company, people, attempts }, go, setupTask } = useSession();
    const [index, select] = useState(0);
    const [onlyRetakes, filter] = useState(false);
    const members = people.filter(p => p.role === "rep");
    const rows = [...blocks, "Итоговый экзамен"].map((title, block) => {
        const roster = members.map(person => {
            const mine = attempts.filter(item => item.kind === "exam" && item.memberId === person.id && item.index === block);
            const best = mine.length ? Math.max(...mine.map(a => a.score)) : null;
            return { person, latest: mine[0], best, passed: best !== null && best >= passingScore };
        });
        return { title, roster, passed: roster.filter(r => r.passed).length,
            retry: roster.filter(r => r.latest && !r.passed).length };
    });
    const row = rows[index];
    const visible = row.roster.filter(r => !onlyRetakes || (r.latest && !r.passed))
        .sort((a, b) => (a.best ?? 101) - (b.best ?? 101));

    return <>
        <Back onClick={close}>К программе</Back>
        <Heading title="Результаты экзаменов" note="Три месяца · По лучшей попытке каждого продавца · Порог сдачи 80%"/>
        <div className="grid items-start gap-4 md:grid-cols-[minmax(15rem,1fr)_minmax(0,1.8fr)]">
            <section className="team-panel space-y-3">
                <h2 className="demo-title">Сдали из {members.length}</h2>
                {rows.map((entry, i) => <button key={i} aria-pressed={i === index}
                    className="demo-option block!" onClick={() => { select(i); filter(false); }}>
                    <span className="flex items-center justify-between gap-2 font-bold">{i === 4 ? "Итоговый" : `Блок ${i + 1}`}
                        <span className="tabular-nums">{entry.passed} из {members.length}</span></span>
                    <progress className="demo-track my-2 block [--bar:var(--success)]" value={entry.passed} max={members.length} aria-label={entry.title} />
                    <span className="demo-note">К пересдаче — {entry.retry} · Без попыток — {members.length - entry.passed - entry.retry}</span>
                </button>)}
            </section>
            <section className="team-panel space-y-4">
                <div>
                    <p className="demo-note mb-1">{activityTitle(company, { kind: "exam", index })}</p>
                    <h2 className="demo-title">{index === 4 ? "Знание продуктов и правил" : row.title}</h2>
                </div>
                <label className="flex items-center gap-2 text-sm"><input type="checkbox" className="size-4 accent-ink" checked={onlyRetakes}
                    onChange={event => filter(event.target.checked)} />Показать только тех, кому нужна пересдача</label>
                <div className="divide-y divide-line border-t border-line">
                    {visible.map(({ person, best, passed, latest }) => <article key={person.id} className="flex flex-wrap items-center justify-between gap-2 py-3">
                        <button className="min-w-0 flex-1 basis-45 rounded-xl text-left hover:underline" onClick={() => go({ page: "team", member: person.id })}>
                            <PersonLabel person={person} hint={!latest ? "Без попыток" : `${passed ? "Сдано" : "К пересдаче"} · Последняя попытка ${dateTime(latest.at)}`} />
                        </button>
                        <Score score={best}/>
                        {!passed && <button className="demo-link" aria-label={`Назначить экзамен, ${person.name}`}
                            onClick={() => setupTask({ kind: "exam", index }, person)}><Icon name="plus" size={16}/>Назначить</button>}
                    </article>)}
                    {!visible.length && <Empty icon="check" text="Среди сдававших нет тех, кому нужна пересдача."/>}
                </div>
            </section>
        </div>
    </>;
}
