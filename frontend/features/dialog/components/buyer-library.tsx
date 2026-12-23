"use client";

import { useState } from "react";
import { createPortal } from "react-dom";
import { useRouter, useSearchParams } from "next/navigation";
import { useQueryClient } from "@tanstack/react-query";
import Link from "next/link";
import { matchesScenario, useBuyerLibrary } from "@/features/dialog/hooks/use-buyer-library";
import { Modal } from "@/shared/components/modal";
import { Icon } from "@/shared/components/icon";
import { startDialogSession } from "@/features/dialog/hooks/use-dialog";
import type { BuyerLevel, BuyerPersona } from "@/features/dialog/hooks/use-dialog";
import { BuyerLevelSelect } from "./buyer-level";
import { BuyerPortrait, ScenarioPhoto } from "./buyer-portrait";
import { mixGroups } from "./buyer-catalog-data";
import { useBuyerCall } from "@/features/dialog/hooks/use-buyer-call";

export function BuyerLibrary() {
    const router = useRouter();
    const recommended = useSearchParams().get("scenario") ?? "";
    const [open, setOpen] = useState(false);

    function close() {
        setOpen(false);
        if (recommended) router.replace("/dialog", { scroll: false });
    }

    return (
        <>
            <div className="scenario-banner">
                <span className="scenario-banner-mark" aria-hidden="true"><Icon name="layers" size={22} /></span>
                <div className="scenario-banner-body">
                    <h2 className="scenario-banner-title">Библиотека переговоров</h2>
                    <p className="scenario-banner-text">50 психотипов клиентов и 100 сценариев из 20 отраслей. Попробуйте одну задачу с разными собеседниками.</p>
                </div>
                <Link href="/dialog/library" className="btn btn-outline scenario-banner-btn">
                    <Icon name="users" size="sm" /> Психотипы и сценарии
                </Link>
                <button className="btn btn-primary scenario-banner-btn" onClick={() => setOpen(true)} aria-haspopup="dialog">
                    Выбрать сценарий <Icon name="arrow-right" size="sm" />
                </button>
            </div>
            {(open || !!recommended) && typeof document !== "undefined" && createPortal(
                <LibraryDialog key={recommended} recommended={recommended} close={close} />, document.body
            )}
        </>
    );
}

interface LibraryDialogProps {
    recommended?: string;
    scenarioId?: string;
    personaId?: string;
    close: () => void;
}

function PersonaPicker({ personas, current, auto, disabled, illustrated, change }: {
    illustrated: boolean;
    personas: BuyerPersona[];
    current: string;
    auto?: BuyerPersona;
    disabled: boolean;
    change: (id: string) => void;
}) {
    const selected = personas.find(item => item.id === current) ?? auto;
    return (
        <div>
            <label htmlFor="buyer-persona" className="block text-sm font-bold text-ink">Психотип клиента</label>
            <div className="mt-1.5 flex items-center gap-2.5">
                {illustrated && selected && <BuyerPortrait id={selected.id} className="size-11 rounded-full" />}
                <select id="buyer-persona" aria-describedby="buyer-persona-hint" className="field min-w-0 flex-1 cursor-pointer"
                    value={current} disabled={disabled} onChange={event => change(event.target.value)}>
                    <option value="">{auto ? `По сценарию · ${auto.title}` : "По сценарию"}</option>
                    {[...new Set(personas.map(item => item.focus))].map(focus => (
                        <optgroup key={focus} label={focus}>
                            {personas.filter(item => item.focus === focus).map(item =>
                                <option key={item.id} value={item.id}>{item.title}</option>)}
                        </optgroup>
                    ))}
                </select>
            </div>
            <p id="buyer-persona-hint" className="mt-2 text-[13px] leading-5 text-ink-2" aria-live="polite">
                {selected?.description ?? "Для этой ситуации клиент будет выбран автоматически."}
            </p>
            {selected && (
                <details className="mt-1 text-[13px] leading-5 text-ink-2">
                    <summary className="cursor-pointer py-1 font-semibold text-ink">Примеры реплик</summary>
                    <div aria-live="polite" aria-atomic="true">
                        {selected.examples.map(example => <blockquote key={example} className="mt-1">«{example}»</blockquote>)}
                    </div>
                </details>
            )}
        </div>
    );
}

export function LibraryDialog({ recommended = "", scenarioId = "", personaId = "", close }: LibraryDialogProps) {
    const router = useRouter();
    const cache = useQueryClient();
    const { data, isLoading, isError, refetch } = useBuyerLibrary();
    const canCall = useBuyerCall(data?.voiceEnabled);
    const fromCatalog = Boolean(scenarioId);
    const [showPicker, setShowPicker] = useState(!fromCatalog);
    const [industry, setIndustry] = useState("");
    const [search, setSearch] = useState("");
    const [selectedId, setSelectedId] = useState(scenarioId || recommended);
    const [chosenId, setChosenId] = useState(personaId);
    const [level, setLevel] = useState<BuyerLevel>("standard");
    const [starting, setStarting] = useState<"chat" | "voice" | null>(null);
    const [error, setError] = useState("");
    const catalog = data?.scenarios ?? [];
    const personas = data?.personas ?? [];
    const chosen = personas.find(item => item.id === chosenId);
    const suggestion = catalog.find(item => item.id === recommended);
    const priority = new Set([scenarioId, recommended, ...(chosen?.scenarioIds ?? [])].filter(Boolean));
    const remaining = catalog.filter(item => !priority.has(item.id));
    const scenarios = [
        ...Array.from(priority).flatMap(id => catalog.find(item => item.id === id) ?? []),
        ...(fromCatalog ? mixGroups(remaining, item => item.industry) : remaining),
    ];
    const industries = [...new Set(catalog.map(item => item.industry))].sort((a, b) => a.localeCompare(b, "ru"));
    const matches = scenarios.filter(item => matchesScenario(item, search, industry));
    const selected = matches.find(item => item.id === selectedId) ?? matches[0];
    const automatic = selected && personas.find(item => item.scenarioIds.includes(selected.id));

    async function begin(channel: "chat" | "voice") {
        if (starting || !data || data.previewOnly || !selected || (channel === "voice" && !canCall)) return;
        setStarting(channel);
        setError("");
        try {
            const session = await startDialogSession(data.bundleId, data.modeId, undefined, undefined, {
                scenarioId: selected.id, difficulty: level,
                ...(chosen ? { personaId: chosen.id } : {}),
            });
            void cache.invalidateQueries({ queryKey: ["dialog", "sessions"] });
            const call = channel === "voice" ? "/voice" : "";
            router.push(`/dialog/${data.bundleId}/${data.modeId}${call}?session=${encodeURIComponent(session.id)}`);
        } catch {
            setError("Не удалось начать разговор. Повторите попытку.");
            setStarting(null);
        }
    }

    function togglePicker() {
        if (showPicker) {
            if (selected) setSelectedId(selected.id);
            setSearch("");
            setIndustry("");
        }
        setShowPicker(!showPicker);
    }

    const actions = selected && !data?.previewOnly ? (
        <div className={fromCatalog ? "w-full md:flex md:items-center md:justify-between md:gap-6" : "mt-auto"}>
            {error ? <p role="alert" className="mb-3 text-sm text-bad">{error}</p> : fromCatalog && (
                <p className="hidden text-[13px] text-ink-3 md:block">Для одного сценария можно пробовать разные психотипы.</p>
            )}
            <div className={fromCatalog ? "flex flex-wrap gap-2 md:w-[46%] md:shrink-0" : "flex flex-wrap gap-2"} aria-busy={!!starting}>
                <button className="btn btn-primary grow" onClick={() => begin("chat")} disabled={!!starting}>
                    <Icon name="message" size="sm" /> {starting === "chat" ? "Открываем чат…" : "Начать чат"}
                </button>
                {canCall && (
                    <button className="btn btn-soft grow" onClick={() => begin("voice")} disabled={!!starting}>
                        <Icon name="phone" size="sm" /> {starting === "voice" ? "Готовим звонок…" : "Позвонить"}
                    </button>
                )}
            </div>
        </div>
    ) : null;

    return (
        <Modal open onClose={() => { if (!starting) close(); }} title={fromCatalog ? "Настройка разговора" : "Библиотека переговоров"}
            size="xl" footer={fromCatalog && actions}>
            {isLoading ? (
                <p className="py-12 text-center" role="status">Загружаем сценарии…</p>
            ) : !scenarios.length ? (
                <div className="flex flex-col items-center gap-4 py-12">
                    <p role="alert">Не удалось загрузить сценарии.</p>
                    <button className="btn btn-soft" onClick={() => void refetch()}>Повторить</button>
                </div>
            ) : (
                <>
                    {isError && (
                        <p role="alert" className="mb-3 text-ink-2">
                            Не удалось обновить библиотеку. Показаны сохранённые данные.{" "}
                            <button className="font-bold underline" onClick={() => void refetch()}>Повторить</button>
                        </p>
                    )}
                    <div className="grid gap-4 md:grid-cols-[minmax(0,0.93fr)_minmax(0,1.07fr)] md:gap-6">
                        {fromCatalog && (
                            <button type="button" className="flex min-h-11 items-center gap-2 rounded-full bg-bg-2 px-4 font-bold text-ink md:hidden"
                                aria-expanded={showPicker} aria-controls="buyer-scenarios" disabled={!!starting}
                                onClick={togglePicker}>
                                <Icon name="search" size="sm" />
                                {showPicker ? "Скрыть поиск" : "Сменить сценарий"}
                                <Icon name="chevron-down" className={`ml-auto ${showPicker ? "rotate-180" : ""}`} size="sm" />
                            </button>
                        )}
                        <fieldset id="buyer-scenarios" disabled={!!starting}
                            className={`min-w-0 md:border-r md:border-line md:pr-6 ${showPicker ? "" : "max-md:hidden"}`}>
                            <legend className="sr-only">Выберите ситуацию</legend>
                            {recommended && !suggestion && (
                                <p role="alert" className="mb-3 text-ink-2">Сценарий из плана больше недоступен. Выберите другой.</p>
                            )}
                            <label className="field-wrap has-ic block">
                                <span className="sr-only">Поиск по сценариям</span>
                                <Icon name="search" size="sm" className="lead-ic" aria-hidden />
                                <input
                                    type="search" className="field w-full" placeholder="Например, аренда или поставки"
                                    value={search} onChange={event => setSearch(event.target.value)}
                                />
                            </label>
                            <label className="mt-2 block">
                                <span className="sr-only">Отрасль</span>
                                <select className="field w-full cursor-pointer" value={industry} onChange={event => setIndustry(event.target.value)}>
                                    <option value="">Все отрасли</option>
                                    {industries.map(item => <option key={item}>{item}</option>)}
                                </select>
                            </label>
                            <p role="status" className="my-3 text-xs font-semibold text-ink-3">Найдено {matches.length} из {scenarios.length}</p>
                            {matches.length ? (
                                <>
                                    <label className="block md:hidden">
                                        <span className="sr-only">Ситуация</span>
                                        <select className="field w-full" value={selected.id} onChange={event => { setSelectedId(event.target.value); setError(""); }}>
                                            {matches.map(item => (
                                                <option key={item.id} value={item.id}>
                                                    {item.title}{!fromCatalog && chosen?.scenarioIds.includes(item.id) && " · Подходит психотипу"}
                                                </option>
                                            ))}
                                        </select>
                                    </label>
                                    <div key={industry + search} className="hidden max-h-[min(44dvh,390px)] space-y-1 overflow-y-auto overscroll-contain pr-1 md:block">
                                        {matches.map(item => (
                                            <label key={item.id} className="flex cursor-pointer items-center justify-between gap-2 rounded-xl border border-transparent px-3 py-2.5 hover:bg-bg-2 has-checked:border-line-strong has-checked:bg-primary-soft has-focus-visible:outline-2 has-focus-visible:-outline-offset-2 has-focus-visible:outline-ink">
                                                <input
                                                    type="radio" name="buyer-scenario" className="sr-only"
                                                    checked={item.id === selected?.id}
                                                    onChange={() => { setSelectedId(item.id); setError(""); }}
                                                />
                                                {fromCatalog && !industry && <ScenarioPhoto industry={item.industry} thumbnail />}
                                                <span className="min-w-0 flex-1">
                                                    <span className="block text-xs text-ink-2">
                                                        {chosen?.scenarioIds.includes(item.id) && "Подходит психотипу · "}{item.industry}
                                                    </span>
                                                    <span className="mt-0.5 block font-bold leading-5 text-ink">{item.title}</span>
                                                </span>
                                                {item.id === selected?.id && <Icon name="check" size="md" className="shrink-0 text-ink" aria-hidden />}
                                            </label>
                                        ))}
                                    </div>
                                </>
                            ) : (
                                <button className="btn btn-soft" onClick={() => { setIndustry(""); setSearch(""); }}>Сбросить фильтры</button>
                            )}
                        </fieldset>
                        {selected ? (
                            <section className="flex min-w-0 flex-col gap-4 md:gap-5" aria-labelledby="buyer-title">
                                <div aria-live="polite">
                                    <p className="text-xs font-semibold text-ink-3">
                                        {selected.id === recommended && "Из вашего плана · "}{selected.industry}
                                    </p>
                                    <h3 id="buyer-title" className="mt-1 text-xl font-bold leading-tight tracking-tight text-ink md:text-[23px]">{selected.title}</h3>
                                    <p className="mt-2.5 leading-relaxed">{selected.brief}</p>
                                    <div className={`mt-4 flex gap-2.5 rounded-xl p-3.5 text-ink ${fromCatalog ? "bg-library-mint" : "bg-bg-2"}`}>
                                        <Icon name="target" size="lg" className="shrink-0" aria-hidden />
                                        <div><h4 className="font-bold">Ваша цель</h4><p className="mt-1 leading-relaxed">{selected.goal}</p></div>
                                    </div>
                                </div>
                                {personas.length > 0 && (
                                    <PersonaPicker illustrated={fromCatalog} personas={personas} current={chosen?.id ?? ""} auto={automatic}
                                        disabled={!!starting} change={id => { setSelectedId(selected.id); setChosenId(id); setError(""); }} />
                                )}
                                <BuyerLevelSelect level={level} onChange={setLevel} disabled={!!starting} />
                                {data?.previewOnly ? (
                                    <div className="mt-auto rounded-xl border border-line p-3">
                                        <p className="text-sm font-bold text-ink">Предпросмотр тренировки</p>
                                        <p className="mt-1 text-[13px] leading-5 text-ink-2">
                                            Здесь можно менять условия. Чат и звонок доступны в подключённом приложении.
                                        </p>
                                    </div>
                                ) : !fromCatalog && actions}
                            </section>
                        ) : (
                            <div className="self-center text-center"><h3 className="font-bold text-ink">Ничего не нашли</h3><p className="mt-1">Попробуйте другие слова или выберите другую отрасль.</p></div>
                        )}
                    </div>
                </>
            )}
        </Modal>
    );
}
