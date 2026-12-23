import { useState } from "react";
import { Icon } from "@/shared/components/icon";
import { GeoAvatar } from "@/shared/components/geo-avatar";
import { activityTitle } from "../course";
import { nextLine, respond, scoreDialog } from "../conversation";
import { passingScore, skills, type Attempt, type Exchange, type Scenario } from "../domain";
import { dateTime } from "../time";
import { destination, useSession } from "../session";
import { Back, BrandArt, CompanyMark, Empty, Heading, Score } from "./common";
import { ReadAloud, Reply } from "./reply";

function ConversationReview({ scenario, dialog }: { scenario: Scenario; dialog: Exchange[] }) {
    const score = scoreDialog(dialog);
    const success = score >= passingScore;
    const passed = dialog.flatMap(exchange => exchange.passed).filter(Boolean).length;
    return <div className="space-y-4">
        <section className="relative isolate overflow-hidden rounded-[22px] bg-chart p-5 text-white sm:px-7">
            <div className="flex flex-wrap items-center gap-x-6 gap-y-3">
                <strong className="text-[3.6rem] leading-none font-extrabold tracking-[-.05em] text-primary">{score}%</strong>
                <div>
                    <h2 className="text-xl font-extrabold">{success ? "Тренировка пройдена" : "Стоит повторить"}</h2>
                    <p className="text-sm text-white/85">Выполнено критериев — {passed} из 6. Цель — 80%.</p>
                </div>
            </div>
            <p className="mt-4 border-t border-white/20 pt-4 text-sm">Ответ клиента · «{nextLine(scenario, dialog)}»</p>
        </section>
        <p className="demo-note">Демо проверяет ключевые слова по шести критериям. Оно может пропустить синонимы или не распознать отрицание. Оценка служит для учебного разбора.</p>
        {dialog.map((entry, index) => {
            const step = scenario.turns[index];
            return <article className="team-panel space-y-3" key={index}>
                <div className="flex flex-wrap items-center justify-between gap-2">
                    <h3 className="demo-title">{["Начало разговора", "Уточнение", "Следующий шаг"][index]}</h3>
                    <span className="demo-note">{entry.passed.filter(Boolean).length} из 2</span>
                </div>
                <p className="text-sm text-ink-secondary">Клиент · «{entry.client}»</p>
                <p className="rounded-2xl bg-surface-3 px-4 py-3 text-sm font-semibold">{entry.reply}</p>
                <ul className="space-y-1.5">{step.checks.map(([label], i) => <li key={label} className={`flex items-center gap-2 text-sm ${entry.passed[i] ? "text-positive" : "text-negative"}`}>
                    <Icon name={entry.passed[i] ? "check" : "close"} size={16}/>
                    <span className="sr-only">{entry.passed[i] ? "Выполнено" : "Пропущено"}.</span>{label}
                </li>)}</ul>
                {entry.passed.includes(false) && <div className="mt-3 space-y-2 border-t border-line pt-3">
                    <p className="demo-note">{step.advice}</p>
                    <p className="text-sm">Пример · «{step.example}»</p>
                </div>}
            </article>;
        })}
    </div>;
}

function Call({ index, voice }: { index: number; voice: boolean }) {
    const { workspace: { company }, actor, go, record } = useSession();
    const [dialog, update] = useState<Exchange[]>([]);
    const [read, toggle] = useState(voice);
    const [hint, showHint] = useState(false);
    const scenario = company.scenarios[index];
    const current = scenario.turns[dialog.length];
    const line = nextLine(scenario, dialog);

    function submit(text: string) {
        const next = respond(scenario, dialog, text);
        update(next);
        showHint(false);
        if (next.length === scenario.turns.length) record({ kind: "call", index, score: scoreDialog(next), dialog: next });
        window.scrollTo({ top: 0, behavior: "instant" });
    }

    return <div className="mx-auto max-w-[57rem] space-y-4">
        <Back onClick={() => go({ page: "practice" })}>К сценариям</Back>
        <Heading title={scenario.title} note={`${company.name} · ${actor.name} · ${skills[index]}`}>
            {!current && <>
                <button className="demo-control" onClick={() => update([])}>Повторить</button>
                <button className="demo-primary" onClick={() => go({ page: actor.role === "rep" ? "tasks" : "personal" })}>
                    {actor.role === "rep" ? "Мои задания" : "Мой прогресс"} <Icon name="arrow-right" size={16}/>
                </button>
            </>}
        </Heading>
        {current ? <div className="grid items-start gap-4 md:grid-cols-[minmax(0,1.8fr)_minmax(14rem,1fr)]">
            <section className="team-panel space-y-4">
                <div className="flex items-center justify-between gap-2">
                    <span className="flex items-center gap-2.5 text-sm font-bold"><GeoAvatar seed={scenario.partner} size={38} circle/>{scenario.partner}</span>
                    <span className="shrink-0 text-xs text-ink-secondary">{dialog.length + 1} из 3</span>
                </div>
                <progress className="demo-track block [--bar:var(--success)]" value={dialog.length + 1} max={3} aria-label="Реплика клиента"/>
                {dialog.length > 0 && <details className="text-sm text-ink-secondary">
                    <summary className="font-bold">Предыдущие реплики</summary>
                    {dialog.map((entry, i) => <div key={i} className="mt-3 space-y-1">
                        <p>{entry.client}</p><p className="text-ink">{entry.reply}</p>
                    </div>)}
                </details>}
                <div className="rounded-2xl rounded-tl-sm bg-surface-3 px-4 pt-4 pb-1">
                    <p aria-live="polite" className="text-[1.14rem] leading-snug font-bold tracking-tight">{line}</p>
                    <ReadAloud key={line} text={line} auto={read}/>
                </div>
                <Reply key={dialog.length} onSubmit={submit} voice={read} example={current.example}
                    action={dialog.length === 2 ? "Завершить" : "Ответить"} />
            </section>
            <aside className="space-y-4">
                <section className="team-panel space-y-3">
                    <h2 className="demo-title">Ваша задача</h2>
                    <p className="text-sm font-semibold">{scenario.goal}</p>
                    <p className="demo-note">{scenario.situation}</p>
                    <button className="demo-link" aria-expanded={hint} onClick={() => showHint(!hint)}><Icon name="lightbulb" size={17}/>{hint ? "Скрыть подсказку" : "Подсказка"}</button>
                    {hint && <p className="rounded-xl bg-primary-soft p-3 text-sm">{current.advice}</p>}
                </section>
                <label className="flex items-center gap-2 px-2 text-sm font-semibold"><input type="checkbox" className="size-4 accent-ink" checked={read} onChange={event => toggle(event.target.checked)} />Озвучивать клиента</label>
                <p className="demo-note px-2">Демо оценивает ключевые слова. Нажмите «Взять пример», чтобы увидеть подходящую реплику.</p>
            </aside>
        </div> : <ConversationReview scenario={scenario} dialog={dialog}/>}
    </div>;
}

export function Practice() {
    const { workspace: { company }, actor, go, route, setupTask } = useSession();
    function select(index: number, voice: boolean) {
        go({ page: "practice", activity: { kind: "call", index }, voice });
    }
    if (route.activity) return <Call index={route.activity.index} voice={route.voice ?? false}/>;

    return <>
        <Heading title="Практика" note="Три реплики клиента и разбор по шести критериям. Можно отвечать голосом или текстом.">
            <button className="demo-control" onClick={() => go({ page: "reviews" })}><Icon name="message" size={16}/>Примеры переговоров</button>
        </Heading>
        <section className="relative isolate overflow-hidden rounded-[22px] bg-company p-5 text-white sm:p-7">
            <BrandArt company={company} />
            <div className="relative space-y-3 sm:max-w-[66%]">
                <p className="flex items-center gap-2 text-sm font-bold text-company-light"><CompanyMark company={company} size={30}/>{company.name}</p>
                <h2 className="text-3xl leading-tight font-extrabold tracking-tight">{company.scenarios[0].title}</h2>
                <p className="max-w-[52ch] text-sm text-white/90">{company.scenarios[0].situation}</p>
                <div className="flex flex-wrap items-center gap-3 pt-1">
                    <button className="demo-primary" onClick={() => select(0, true)}><Icon name="phone" size={17}/>Позвонить</button>
                    <button className="inline-flex min-h-10 items-center gap-2 rounded-xl border border-white/45 px-4 text-sm font-bold hover:bg-white/10" onClick={() => select(0, false)}>
                        <Icon name="message" size={17}/>Начать чат
                    </button>
                    {actor.role !== "rep" && <button className="min-h-10 px-2 text-sm font-bold hover:underline" onClick={() => setupTask({ kind: "call", index: 0 })}>Назначить</button>}
                </div>
            </div>
        </section>
        <section className="overflow-hidden rounded-[20px] border border-line bg-surface">
            {company.scenarios.slice(1).map((scenario, i) => <article key={scenario.title} className="flex flex-wrap items-center gap-4 border-b border-line p-4 last:border-0 sm:p-5">
                <GeoAvatar seed={scenario.partner} size={44} circle/>
                <div className="min-w-0 flex-1 basis-65">
                    <p className="demo-note">{skills[i + 1]} · {scenario.partner}</p>
                    <h2 className="demo-title mt-1.5">{scenario.title}</h2>
                    <p className="demo-note mt-1.5 max-w-[58ch]">{scenario.goal}</p>
                </div>
                <div className="flex flex-wrap items-center gap-2">
                    <button className="demo-control" onClick={() => select(i + 1, true)}><Icon name="phone" size={17}/>Позвонить</button>
                    <button className="demo-control" onClick={() => select(i + 1, false)}>Чат</button>
                    {actor.role !== "rep" && <button className="demo-link px-2" onClick={() => setupTask({ kind: "call", index: i + 1 })}>Назначить</button>}
                </div>
            </article>)}
        </section>
        {actor.role !== "rep" && <p className="demo-note">Ваша попытка появится в личном прогрессе. Для обновления общей аналитики выберите роль сотрудника.</p>}
    </>;
}

function ReviewLink({ item }: { item: Attempt }) {
    const { go, workspace } = useSession();
    const label = item.live ? workspace.people.find(p => p.id === item.memberId)?.name
        : item.score >= passingScore ? "Удачный разговор" : "Неудачный разговор";
    return <button className="demo-option justify-between" onClick={() => go({ page: "reviews", review: item })}>
        <span className="min-w-0">
            <strong className="block">{label}</strong>
            <span className="demo-note">{item.live ? `${activityTitle(workspace.company, item)} · ` : ""}{dateTime(item.at)}</span>
        </span>
        <span className="flex shrink-0 items-center gap-1"><Score score={item.score}/><Icon name="chevron-right" size={16}/></span>
    </button>;
}

export function Reviews() {
    const { workspace: { company, attempts }, actor, go, route } = useSession();
    const review = route.review;
    const visible = attempts.filter(item => item.dialog && (!item.live || actor.role !== "rep" || item.memberId === actor.id));
    const live = visible.filter(a => a.live);
    const [tab, select] = useState(live.length ? "local" : "examples");
    if (review?.dialog && visible.includes(review)) return <div className="mx-auto max-w-[53rem] space-y-4">
        <Back onClick={() => go({ page: "reviews" })}>К разборам</Back>
        <Heading title={activityTitle(company, review)} note={`${dateTime(review.at)} · ${review.live ? "Звонок этой встречи" : "Учебный пример"}`}>
            <button className="demo-primary" onClick={() => go(destination({ kind: "call", index: review.index }))}>Тренироваться</button>
        </Heading>
        <ConversationReview scenario={company.scenarios[review.index]} dialog={review.dialog}/>
    </div>;
    return <>
        <Heading title="Разборы переговоров" note="Сравните, как меняется реакция клиента после разных ответов."/>
        <div className="flex flex-wrap gap-2">
            <button className="demo-control aria-pressed:border-ink!" aria-pressed={tab === "examples"} onClick={() => select("examples")}>Учебные примеры</button>
            <button className="demo-control aria-pressed:border-ink!" aria-pressed={tab === "local"} onClick={() => select("local")}>Эта встреча · {live.length}</button>
        </div>
        {tab === "examples" ? company.scenarios.map((scenario, index) => <section key={index} className="team-panel">
            <h2 className="demo-title">{scenario.title}</h2><p className="demo-note mt-1.5">{scenario.goal}</p>
            <div className="mt-4 grid gap-2 sm:grid-cols-2">{visible.filter(item => !item.live && item.index === index)
                .sort((a, b) => b.score - a.score).map(item => <ReviewLink item={item} key={item.memberId}/>)}</div>
        </section>) : <div className="team-panel space-y-2">{live.length ? live.map((item, i) => <ReviewLink item={item} key={i}/>)
            : <Empty icon="message" text="Пройдите тренировку в разделе «Практика», чтобы увидеть свой диалог."/>}</div>}
    </>;
}
