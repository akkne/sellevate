import { useId, useMemo, useState, type CSSProperties, type KeyboardEvent, type PointerEvent } from "react";
import { Icon } from "@/shared/components/icon";
import { percent, type Summary } from "../metrics";
import { shortDate } from "../time";

function range(bucket: Summary["trend"][number]) {
    const first = shortDate(bucket.start);
    const last = shortDate(bucket.end);
    return first === last ? first : `${first} – ${last}`;
}

function shape(trend: Summary["trend"]) {
    const filled = trend.flatMap((item, index) => item.score === null ? [] : [{ ...item, index, score: item.score }]);
    const floor = Math.min(60, Math.floor(Math.min(...filled.map(item => item.score)) / 20) * 20);
    const y = (score: number) => 100 * (100 - score) / (100 - floor);
    const ticks = Array.from({ length: (100 - floor) / 20 + 1 }, (_, i) => ({ value: 100 - 20 * i, y: y(100 - 20 * i) }));
    const first = filled.at(0)?.index ?? 0;
    const last = filled.at(-1)?.index ?? trend.length - 1;
    const x = (index: number) => last === first ? 50 : 100 * (index - first) / (last - first);
    const points = filled.map(item => ({ ...item, x: x(item.index), y: y(item.score), date: range(item) }));
    // Horizontal tangents through recorded observations. No extrapolation or
    // overshoot, and the cursor only displays measured values.
    const path = points.map((p, index) => {
        if (!index) return `M${p.x},${p.y}`;
        const prev = points[index - 1];
        const radius = (p.x - prev.x) * .33;
        return `C${prev.x + radius},${prev.y} ${p.x - radius},${p.y} ${p.x},${p.y}`;
    }).join("");
    const dates = Array.from({ length: 5 }, (_, i) => {
        const bucket = trend[Math.round(first + (last - first) * i / 4)];
        return shortDate(i === 4 ? bucket.end : bucket.start);
    });
    return { points, ticks, path, dates, total: points.reduce((sum, p) => sum + p.count, 0) };
}

export function Trend({ data }: { data: Pick<Summary, "trend" | "average"> }) {
    const id = useId();
    const [active, setActive] = useState<number | null>(null);
    const { points, ticks, path, dates, total } = useMemo(() => shape(data.trend), [data.trend]);
    const end = points.length - 1;
    const index = active === null ? end : Math.min(active, end);
    const point = points[index];
    const inspecting = active !== null && !!point;
    const delta = points.length > 1 ? point.score - points[inspecting ? Math.max(0, index - 1) : 0].score : null;
    const score = inspecting ? point.score : data.average;
    function inspect(event: PointerEvent<HTMLDivElement>) {
        const bounds = event.currentTarget.getBoundingClientRect();
        const pos = (event.clientX - bounds.left) * 100 / bounds.width;
        const nearest = points.findIndex((p, i) => !points[i + 1] || pos < (p.x + points[i + 1].x) / 2);
        if (nearest >= 0 && nearest !== active) setActive(nearest);
    }
    function navigate(event: KeyboardEvent) {
        const keys: Record<string, number | null> = {
            ArrowLeft: index - 1, ArrowDown: index - 1, ArrowRight: index + 1,
            ArrowUp: index + 1, Home: 0, End: end, Escape: null,
        };
        if (!Object.hasOwn(keys, event.key)) return;
        event.preventDefault();
        const step = keys[event.key];
        setActive(step === null ? null : Math.max(0, Math.min(step, end)));
    }
    return <section aria-label="Динамика оценок" className="demo-panel trend-card">
        <div className="trend-caption">
            <h2 className="demo-title">Средняя оценка тренировок</h2>
            <span className="target-legend"><i/>Цель 80%</span>
        </div>
        <div className="trend-metric">
            <strong data-chart-score="">{percent(score)}</strong>
            {delta !== null && delta !== 0 && <span className={`trend-delta ${delta < 0 ? "down" : ""}`}
                title={inspecting ? "Изменение с предыдущей точки" : "Изменение между первой и последней точкой"}>
                <Icon name="arrow-up" size={15}/><span className="sr-only">{delta > 0 ? "Рост на" : "Снижение на"} </span>{Math.abs(delta)} п. п.
            </span>}
            <span className="trend-sub">{inspecting ? point.date : `Тренировок за период — ${total}`}</span>
        </div>
        {!point ? <p className="m-auto text-center text-sm text-ink-secondary">За этот период тренировок нет</p> : <>
            <div className="trend-plot" role="slider" aria-label="Оценка тренировок по датам" tabIndex={0}
                aria-valuemin={1} aria-valuemax={points.length} aria-valuenow={index + 1}
                aria-valuetext={`${point.date}, ${point.score}%, тренировок ${point.count}`}
                onFocus={event => { if (event.currentTarget.matches(":focus-visible")) setActive(end); }}
                onKeyDown={navigate} onBlur={() => setActive(null)}
                onPointerDown={event => { event.currentTarget.setPointerCapture(event.pointerId); inspect(event); }}
                onPointerMove={inspect} onPointerEnter={inspect}
                onPointerLeave={event => { if (event.pointerType === "mouse") setActive(null); }}
                onPointerCancel={() => setActive(null)}
                style={{ "--cx": `${point.x}%`, "--cy": `${point.y}%` } as CSSProperties}>
                {ticks.map(tick => <div key={tick.value} className={`trend-tick ${tick.value === 80 ? "goal" : ""}`}
                    style={{ top: `${tick.y}%` }}><span>{tick.value}%</span></div>)}
                <svg aria-hidden="true" viewBox="0 0 100 100" preserveAspectRatio="none" className="trace">
                    <defs>
                        <linearGradient id={id} x1="0%" y1="0%" x2="0%" y2="100%">
                            <stop stopColor="var(--trace-fill, #a5edb1)" stopOpacity=".66"/>
                            <stop offset="1" stopColor="var(--trace-fill, #a5edb1)" stopOpacity=".015"/>
                        </linearGradient>
                    </defs>
                    {points.length > 1 && <path d={`${path}L100,100L0,100Z`} fill={`url(#${id})`}/>}
                    <path d={path} fill="none" stroke="var(--trace)" strokeWidth="2.55" strokeLinecap="round" vectorEffect="non-scaling-stroke"/>
                </svg>
                {inspecting && <>
                    <div className="trend-cross-y"/><div className="trend-cross-x"/>
                    <div className={`trend-tooltip ${point.x > 50 ? "before" : ""}`} data-chart-tooltip="">
                        <b>{point.score}%</b><span>Тренировок — {point.count}</span>
                    </div>
                </>}
                <span className="trace-dot"/>
            </div>
            <div aria-hidden="true" className="trend-dates">{(points.length > 1 ? dates : [point.date]).map((date, i) =>
                <span key={i}>{date}</span>)}</div>
        </>}
    </section>;
}
