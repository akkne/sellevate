import { type ReactNode } from "react";
import { Icon, type IconName } from "@/shared/components/icon";
import { GeoAvatar } from "@/shared/components/geo-avatar";
import type { Company, Person } from "../domain";
import { resolveHeatMapTone } from "@/features/org-team/utils/heat-map-scale";
import { percent } from "../metrics";
import { periods } from "../time";
import type { Period } from "../domain";

export function CompanyMark({ company, size = 38 }: { company: Company; size?: number }) {
    return <svg aria-hidden="true" width={size} height={size} viewBox="0 0 42 42" data-brand={company.id} className="shrink-0 rounded-[28%] bg-company text-company-light">
        {company.id === "freight" ? <g fill="currentColor">
            <path d="M6 22 33 8l-9 25-4-10-10 5 7-8 9-6-13 8Z"/>
            <path fill="white" d="m8 31 9-4-3 5-6 2Z"/>
        </g> : company.id === "homes" ? <g fill="none" stroke="currentColor" strokeWidth="1.7">
            <path d="M9 33V20a12 12 0 0 1 24 0v13H9Zm5 0V20a7 7 0 0 1 14 0v13M21 13V8"/>
            <path d="m16 20 5 9 5-9" stroke="white" />
        </g> : <g fill="currentColor" transform="rotate(-12 21 21)">
            <rect x="9" y="9" width="10" height="10" rx="3"/><rect x="23" y="9" width="10" height="10" rx="3"/>
            <rect x="9" y="23" width="10" height="10" rx="3"/><path d="M23 23h10v10H23z" fill="white" transform="rotate(22 28 28)"/>
        </g>}
    </svg>;
}

export function BrandArt({ company }: { company: Company }) {
    return <svg aria-hidden="true" viewBox="0 0 380 190" className="pointer-events-none absolute inset-y-0 right-0 h-full w-[52%] text-company-light opacity-25 [mask-image:linear-gradient(to_right,transparent_12%,black_44%)] sm:opacity-75" fill="none" stroke="currentColor" preserveAspectRatio="xMaxYMid slice">
        {company.id === "freight" ? <g>
            {Array.from({ length: 16 }, (_, i) => <path key={i} d={`M${20 + i * 7} 210Q${70 + i * 4} ${-20 + i * 6} 410 ${15 + i * 7}`} />)}
            <path d="M76 178Q176 66 284 63T396 8" strokeWidth="2" strokeDasharray="4 6"/>
            <circle cx="284" cy="63" r="6" fill="currentColor"/>
        </g> : company.id === "homes" ? Array.from({ length: 13 }, (_, i) => <path key={i} d={`M${85 + i * 17} 226V126a128 128 0 1 1 256 0v100`} strokeWidth="1.6"/>) :
            Array.from({ length: 17 }, (_, i) => <rect key={i} x={80 + i * 12} y={5 + i * 2} width="168" height="168" strokeWidth="1.4" rx={8 + i * 3} transform={`rotate(${15 + i * 3} 270 95)`}/>)}
    </svg>;
}

export function PersonLabel({ person, hint, size = 36 }: { person: Person; hint?: string; size?: number }) {
    return <span className="flex min-w-0 items-center gap-2.5 text-left">
        <GeoAvatar seed={person.id} size={size} circle />
        <span className="min-w-0">
            <span className="block text-sm leading-tight font-bold text-ink">{person.name}</span>
            {hint && <span className="mt-1 block text-xs leading-tight text-ink-secondary">{hint}</span>}
        </span>
    </span>;
}

export function Heading({ title, note, children }: { title: string; note?: ReactNode; children?: ReactNode }) {
    return <header className="flex flex-wrap items-center justify-between gap-3">
        <div className="min-w-0"><h1 className="screen-title">{title}</h1>
            {note && <div className="demo-note mt-1.5">{note}</div>}</div>
        {children && <div className="flex max-w-full flex-wrap items-center gap-2">{children}</div>}
    </header>;
}

export function Back({ onClick, children }: { onClick: () => void; children: ReactNode }) {
    return <button type="button" className="demo-link" onClick={onClick}><Icon name="arrow-left" size={16}/>{children}</button>;
}

const toneClasses = {
    strong: "bg-good-soft text-positive",
    plain: "bg-surface-3 text-ink-2",
    weak: "bg-warn-soft text-caution",
    critical: "bg-bad-soft text-negative",
    unmeasured: "bg-surface-2 text-ink-secondary",
};

export function Score({ score }: { score: number | null }) {
    return <span className={`inline-flex min-w-13 justify-center rounded-lg px-2 py-1.5 text-sm font-bold tabular-nums ${toneClasses[resolveHeatMapTone(score)]}`}>
        {percent(score)}
    </span>;
}

export function Empty({ text, icon = "search" }: { text: string; icon?: IconName }) {
    return <div role="status" className="flex flex-col items-center gap-3 px-5 py-10 text-center text-sm text-ink-secondary">
        <Icon name={icon} size={26}/>{text}
    </div>;
}

export function Search({ label, value, onChange }: { label: string; value: string; onChange: (q: string) => void }) {
    return <label className="relative block min-w-0">
        <Icon name="search" className="absolute top-1/2 left-3 -translate-y-1/2 text-ink-secondary" size={17} />
        <input type="search" autoComplete="off" spellCheck={false} className="demo-input pl-9!" aria-label={label} placeholder={label} value={value}
            onChange={event => onChange(event.target.value)} />
    </label>;
}

export function PeriodPicker({ value, change }: { value: Period; change: (period: Period) => void }) {
    return <div className="inline-flex max-w-full gap-0.5 rounded-xl border border-line bg-surface-3 p-1" role="group" aria-label="Период отчёта">
        {periods.map(p => <button key={p.value} aria-pressed={p.value === value} onClick={() => change(p.value)}
            className="min-h-8 rounded-lg px-3 text-[.83rem] font-semibold whitespace-nowrap text-ink-secondary hover:text-ink aria-pressed:bg-surface aria-pressed:text-ink aria-pressed:shadow-xs">
            {p.label}
        </button>)}
    </div>;
}

export function Field({ label, children }: { label: string; children: ReactNode }) {
    return <label className="block min-w-0 space-y-1.5">
        <span className="block text-sm font-bold text-ink">{label}</span>
        {children}
    </label>;
}

export const normalized = (s: string) => s.trim().toLocaleLowerCase("ru-RU").replaceAll("ё", "е");
