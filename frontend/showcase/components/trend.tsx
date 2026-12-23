import { useId, useState, type CSSProperties } from "react";
import { CoverArtwork } from "@/features/skills/components/skill-cover";
import { percent, type Summary } from "../metrics";
import { shortDate } from "../time";

function range(bucket: Summary["trend"][number]) {
    const first = shortDate(bucket.start);
    const last = shortDate(bucket.end);
    return first === last ? first : `${first} – ${last}`;
}

export function Trend({ data }: { data: Pick<Summary, "trend" | "average"> }) {
    const id = useId();
    const [active, setActive] = useState<number | null>(null);
    const { trend } = data;
    const selected = active === null ? null : trend[active];
    const valid = trend.flatMap(point => point.score === null ? [] : [point.score]);
    const floor = Math.min(50, Math.floor(Math.min(...valid) / 20) * 20);
    const y = (score: number) => 100 * (100 - score) / (100 - floor);
    const x = (index: number) => 100 * index / (trend.length - 1);
    const points = trend.flatMap((item, index) => item.score === null ? [] :
        [{ x: x(index), y: y(item.score), index, item }]);
    const first = points[0];
    const last = points[points.length - 1];
    const description = first && last && first !== last
        ? `В начале — ${percent(first.item.score)} · В конце — ${percent(last.item.score)}`
        : "Среднее по всем попыткам";
    const line = points.map(p => `${p.x},${p.y}`).join(" ");
    const ticks = [100, 80, 60, 40, 20, 0].filter(value => value >= floor);

    return <section aria-label="Динамика оценок" className="relative isolate flex min-w-0 flex-col overflow-hidden rounded-[22px] bg-chart p-5 text-white sm:px-6">
        <CoverArtwork blockNumber={1} className="top-0! h-36 w-[45%] opacity-20 [mask-image:linear-gradient(to_bottom,black,transparent)]" />
        <div className="flex items-start justify-between gap-2">
            <div>
                <h2 className="text-sm font-bold text-white/85">Средняя оценка тренировок</h2>
                <p className="mt-1 text-[3.4rem] leading-none font-extrabold tracking-[-.055em] tabular-nums">{percent(data.average)}</p>
            </div>
            <span className="flex items-center gap-1.5 rounded-full bg-white/10 px-2.5 py-1.5 text-xs font-semibold whitespace-nowrap">
                <span aria-hidden="true" className="w-4 border-t border-dashed border-white/75"/> Цель 80%
            </span>
        </div>
        <div className="mt-2 mb-4 min-h-5 text-xs leading-snug text-white/80" aria-live="polite">
            {selected ? `${range(selected)} · ${percent(selected.score)} · Тренировок — ${selected.count}`
                : `${description}${valid.length < trend.length ? " · Пропуски отмечены пунктиром" : ""}`}
        </div>
        <div className="relative mr-2 ml-8 min-h-34 flex-1" onMouseLeave={() => setActive(null)}>
            {ticks.map(tick => <div key={tick} style={{ "--tick": `${y(tick)}%` } as CSSProperties}
                className={`pointer-events-none absolute inset-x-0 top-(--tick) border-t ${tick === 80 ? "border-dashed border-white/55" : "border-chart-grid"}`}>
                <span className="absolute -left-9 -translate-y-1/2 text-[.7rem] text-white/70 tabular-nums">{tick}%</span>
            </div>)}
            <svg viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true" className="absolute inset-0 size-full overflow-visible">
                <defs><linearGradient id={id} x1="0%" y1="0%" x2="0%" y2="100%">
                    <stop stopColor="var(--primary)" stopOpacity=".33"/><stop offset="1" stopColor="var(--primary)" stopOpacity=".01"/>
                </linearGradient></defs>
                {first && last && <polygon points={`${line} ${last.x},100 ${first.x},100`} fill={`url(#${id})`}/>}
                {points.slice(1).map((p, i) => <line key={p.index} x1={points[i].x} x2={p.x} y1={points[i].y} y2={p.y}
                    vectorEffect="non-scaling-stroke" strokeWidth="2.8" strokeLinecap="round" stroke="var(--primary)"
                    strokeDasharray={p.index - points[i].index > 1 ? "4 6" : undefined}/>)}
            </svg>
            {points.map(point => <button key={point.index} style={{ "--dx": `${point.x}%`, "--dy": `${point.y}%` } as CSSProperties}
                className="group absolute top-(--dy) left-(--dx) grid size-6 -translate-1/2 place-items-center rounded-full focus-visible:z-10"
                aria-label={`${range(point.item)}, оценка ${point.item.score}%, тренировок ${point.item.count}`}
                onFocus={() => setActive(point.index)} onBlur={() => setActive(null)}
                onClick={() => setActive(point.index)} onMouseEnter={() => setActive(point.index)}>
                <span className={`block rounded-full border-2 border-primary transition-all ${active === point.index || (active === null && point === last) ? "size-3 bg-primary ring-4 ring-primary/25" : "size-2 bg-chart"}`} />
            </button>)}
            {!points.length && <span className="absolute inset-0 grid place-items-center text-sm">За этот период тренировок нет</span>}
        </div>
        <div className="mt-4 ml-5 flex justify-between text-[.73rem] text-white/75">
            {[0, 1, 2, 3].map(step => <span key={step}>{shortDate(step === 3 ? trend[trend.length - 1].end : trend[Math.round(step * (trend.length - 1) / 3)].start)}</span>)}
        </div>
    </section>;
}
