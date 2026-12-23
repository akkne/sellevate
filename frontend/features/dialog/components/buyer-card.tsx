import { useState } from "react";
import { Icon } from "@/shared/components/icon";
import type { BuyerPersona, BuyerScenario } from "../hooks/use-dialog";
import type { CatalogEntry, Choice } from "./buyer-catalog-data";
import { BuyerPortrait, ScenarioPhoto } from "./buyer-portrait";

type Pick = (choice: Choice) => void;

function paper(focus: string) {
    switch (focus) {
        case "Деньги":
        case "Поддержка":
        case "Самостоятельность":
            return "bg-library-mint";
        case "Время":
        case "Точность условий":
            return "bg-library-apricot";
        case "Мнение команды":
        case "Доказательства":
            return "bg-library-iris";
        default:
            return "bg-library-lime";
    }
}

function SampleLines({ persona, initial, compact }: { persona: BuyerPersona; initial: number; compact: boolean }) {
    const [example, setExample] = useState(initial);
    const { examples } = persona;
    if (!examples.length) return null;
    return (
        <div className={`flex flex-col justify-between rounded-[18px] ${paper(persona.focus)} ${examples.length === 1 ? "pb-4" : ""} ${compact ? "mt-auto px-4 pt-4" : "grow px-6 pt-5 library-short:px-5 library-short:pt-4"}`}>
            <blockquote aria-live="polite" aria-atomic="true"
                className={compact ? "min-h-12 text-[14px] leading-snug font-semibold" : "flex min-h-[2.6em] max-w-[38ch] grow items-center text-[clamp(19px,1.72vw,27px)] leading-[1.3] font-semibold tracking-[-.035em] text-balance library-short:text-[clamp(18px,1.52vw,22px)]"}>
                «{examples[example] ?? examples[0]}»
            </blockquote>
            {examples.length > 1 && (
                <button type="button" className="group mt-1 flex min-h-11 w-full items-center gap-2 pb-1 text-[12px] font-bold"
                    aria-label={`Другая реплика · ${persona.title}`} onClick={() => setExample(current => (current + 1) % examples.length)}>
                    <span className="mr-auto flex items-center gap-1" aria-hidden="true">
                        {examples.map((_, i) => <span key={i} className={`h-1.5 rounded-full bg-current transition-[width,opacity] ${example === i ? "w-5" : "w-1.5 opacity-25"}`} />)}
                    </span>
                    Другая реплика
                    <span className="grid size-7 place-items-center rounded-full bg-library-muted text-ink transition-colors group-hover:bg-ink group-hover:text-surface">
                        <Icon name="arrow-right" size={15} />
                    </span>
                </button>
            )}
        </div>
    );
}

function Situation({ item, personaId, compact, onPick }: {
    item: BuyerScenario; personaId: string; compact: boolean; onPick: Pick;
}) {
    const action = () => onPick({ personaId, scenarioId: item.id });
    if (compact) {
        return (
            <button type="button" aria-haspopup="dialog" onClick={action}
                className="group flex min-h-12 w-full items-center gap-2 py-2 text-left text-[13px] leading-tight font-bold">
                <ScenarioPhoto industry={item.industry} thumbnail />
                <span className="flex-1">{item.title}</span>
                <Icon name="chevron-right" size="sm" className="shrink-0 motion-safe:transition-transform motion-safe:group-hover:translate-x-0.5" />
            </button>
        );
    }
    return (
        <button type="button" aria-haspopup="dialog" aria-label={item.title} onClick={action}
            className="library-panel group flex w-full flex-col p-2 text-left transition-colors hover:bg-surface">
            <ScenarioPhoto industry={item.industry} />
            <span className="flex w-full flex-1 items-center gap-2 px-2.5 py-2.5 library-short:px-2 library-short:py-1.5">
                <span className="min-w-0 flex-1">
                    <span className="block text-[12px] leading-snug font-medium text-ink-3">{item.industry}</span>
                    <span className="mt-1 block text-[16px] leading-tight font-bold tracking-[-.025em] library-short:text-[15px]">{item.title}</span>
                </span>
                <span className="library-circle size-9 group-hover:bg-ink group-hover:text-surface">
                    <Icon name="arrow-up" size={18} className="rotate-45" />
                </span>
            </span>
        </button>
    );
}

function PersonaCard({ entry, compact, onPick, query }: {
    entry: Extract<CatalogEntry, { kind: "persona" }>; compact: boolean; onPick: Pick; query: string;
}) {
    const { item: person, cases, example } = entry;
    const id = `persona-${person.id}`;
    return (
        <article className={compact ? "library-panel flex flex-col gap-4 p-5" : "flex min-w-0 flex-col gap-5 library-short:gap-3"} aria-labelledby={id}>
            <div className={compact ? "contents" : "library-panel flex grow flex-col gap-5 p-5 library-short:gap-3 library-short:p-4"}>
                <div className={compact ? "flex items-center gap-3" : "flex grow items-center gap-6 library-short:gap-4"}>
                    <BuyerPortrait id={person.id} className={compact ? "size-14 rounded-full" : "size-[clamp(106px,min(11vw,17dvh),168px)] rounded-[20px]"} />
                    <div className="min-w-0">
                        <p className={`inline-flex items-center gap-1.5 rounded-full px-2.5 py-1 text-xs font-bold ${paper(person.focus)}`}>{person.focus}</p>
                        <h2 id={id} className={compact
                            ? "mt-1.5 text-lg leading-tight font-bold tracking-[-.03em] text-balance"
                            : "mt-2 text-[clamp(23px,2.1vw,36px)] leading-[1.13] font-bold tracking-[-.045em] text-balance library-short:text-[clamp(22px,1.9vw,28px)]"}>
                            {person.title}
                        </h2>
                        {!compact && <p className="mt-2.5 max-w-[54ch] text-[14px] leading-normal text-ink-2 xl:text-[15px] library-short:mt-2 library-short:text-[14px] library-short:leading-snug">{person.description}</p>}
                    </div>
                </div>
                {compact && <p className="text-sm leading-relaxed text-ink-2">{person.description}</p>}
                <SampleLines key={query} persona={person} initial={example} compact={compact} />
            </div>
            {cases.length > 0 && (
                <div>
                    <h3 className={compact ? "text-xs font-medium text-ink-3" : "mb-2.5 text-xl font-bold tracking-[-.035em] library-short:mb-2 library-short:text-lg"}>Подходящие сценарии</h3>
                    <div className={compact ? "divide-y divide-line" : "grid grid-cols-2 gap-3"}>
                        {cases.map(item => <Situation key={item.id} item={item} personaId={person.id} compact={compact} onPick={onPick} />)}
                    </div>
                </div>
            )}
        </article>
    );
}

function ScenarioCard({ entry, compact, onPick }: {
    entry: Extract<CatalogEntry, { kind: "scenario" }>; compact: boolean; onPick: Pick;
}) {
    const { item, owner } = entry;
    const id = `case-${item.id}`;
    return (
        <article aria-labelledby={id} className={`library-panel flex flex-col ${compact ? "gap-4 p-4" : "justify-between gap-6 p-6 library-short:gap-4 library-short:p-4"}`}>
            <div className={compact ? "flex flex-col gap-3" : "flex items-center gap-5"}>
                {compact ? <ScenarioPhoto industry={item.industry} /> : <ScenarioPhoto industry={item.industry} feature />}
                <div className="min-w-0">
                    <p className="text-[13px] font-semibold text-ink-3">{item.industry}</p>
                    <h2 id={id} className={`mt-1.5 leading-[1.16] font-bold tracking-[-.035em] text-balance ${compact ? "text-lg" : "text-[clamp(24px,2vw,34px)] library-short:text-[clamp(22px,1.95vw,28px)]"}`}>
                        {item.title}
                    </h2>
                    <p className="mt-2.5 text-[14px] leading-relaxed text-ink-2">{item.brief}</p>
                </div>
            </div>
            <div className={`rounded-[18px] bg-library-mint ${compact ? "mt-auto p-4" : "p-5 library-short:p-4"}`}>
                <h3 className="mb-1.5 flex items-center gap-1.5 text-[13px] font-bold"><Icon name="target" size="md" />Ваша цель</h3>
                <p className={compact ? "text-sm font-semibold" : "text-xl leading-snug font-semibold tracking-[-.025em] library-short:text-lg"}>{item.goal}</p>
            </div>
            {owner && (
                <div className={`flex items-center ${compact ? "gap-3" : "gap-4"}`}>
                    <BuyerPortrait id={owner.id} className={compact ? "size-11 rounded-full" : "size-[76px] rounded-full"} />
                    <div>
                        <p className="text-xs font-semibold text-ink-3">Психотип по сценарию</p>
                        <h3 className={`mt-1 leading-tight font-bold tracking-[-.025em] ${compact ? "text-sm" : "text-lg"}`}>{owner.title}</h3>
                        {!compact && <p className="mt-1.5 text-sm text-ink-2">{owner.description}</p>}
                    </div>
                </div>
            )}
            <button className={`library-action ${compact ? "w-full" : "self-end"}`} type="button"
                aria-haspopup="dialog" aria-label={`Настроить разговор · ${item.title}`} onClick={() => onPick({ scenarioId: item.id })}>
                Настроить разговор <Icon name="arrow-right" size="sm" />
            </button>
        </article>
    );
}

export function BuyerCard({ entry, compact = false, onPick, query }: { entry: CatalogEntry; compact?: boolean; onPick: Pick; query: string }) {
    return entry.kind === "persona"
        ? <PersonaCard entry={entry} compact={compact} onPick={onPick} query={query} />
        : <ScenarioCard entry={entry} compact={compact} onPick={onPick} />;
}
