import { useState } from "react";
import { Icon } from "@/shared/components/icon";
import { activityTitle } from "../course";
import { passingScore, skills, type Attempt } from "../domain";
import { destination, useSession } from "../session";
import { dateTime } from "../time";
import { trainingTarget } from "../metrics";
import { Back, Empty, Heading, Score } from "./common";
import { TrainingDialog } from "./dialog";
import { Contact } from "./portrait";
import { Channels } from "./reply";

function ConversationReview({ item }: { item: Attempt }) {
    const { workspace } = useSession();
    const scenario = workspace.company.scenarios[item.index];
    const target = trainingTarget(workspace, item, item.memberId, item.at);
    const checks = scenario.turns.flatMap(s => s.checks);
    const review = item.review;
    if (!review) return null;
    const passed = review.criteria.filter(c => c.met).length;
    const [name] = scenario.partner.split(" · ");
    return <>
        <section className="demo-panel review-head">
            <div className="review-score">{item.score}%</div>
            <div>
                <h2 className="team-heading">{item.score >= target ? "Тренировка пройдена" : "Стоит повторить"}</h2>
                <p className="mt-1 text-sm font-bold">Выполнено критериев — {passed} из 6. {target > passingScore ? "Порог задания" : "Цель"} — {target}%.</p>
                <p className="mt-2 text-sm">{review.summary}</p>
            </div>
        </section>
        <div className="review-columns">
            <section className="demo-panel">
                <h2 className="demo-title mb-4">{item.live ? "Разбор Astra" : "Разбор примера"}</h2>
                <ol className="divide-y divide-line">
                    {review.criteria.map((check, index) => <li key={index} className="flex items-start gap-3 py-3">
                        <span className={`grid size-7 shrink-0 place-items-center rounded-full ${check.met ? "bg-good-soft text-positive" : "bg-bad-soft text-negative"}`}>
                            <Icon name={check.met ? "check" : "close"} size={16}/>
                            <span className="sr-only">{check.met ? "Выполнено" : "Пропущено"}.</span>
                        </span>
                        <div className="min-w-0 text-sm">
                            <h3 className="font-bold">{checks[index]}</h3>
                            {(item.live || check.reason !== review.criteria[index + 1]?.reason) &&
                                <p className="mt-1 text-ink-secondary">{check.reason}</p>}
                            {item.live && check.turn > 0 && <button className="evidence-link" onClick={() => {
                                const answer = document.getElementById(`answer-${check.turn}`);
                                answer?.scrollIntoView({ block: "center" });
                                answer?.focus({ preventScroll: true });
                            }}>К ответу {check.turn}<Icon name="arrow-right" size={14}/></button>}
                        </div>
                    </li>)}
                </ol>
                <div className="mt-3 rounded-2xl bg-surface-3 p-4 text-sm">
                    <h3 className="mb-1.5 font-bold">{item.live ? "Как можно ответить" : "На что обратить внимание"}</h3>
                    <p>{review.next}</p>
                </div>
            </section>
            <section className="demo-panel">
                <div className="flex items-center gap-3">
                    <Contact company={workspace.company.id} index={item.index} size={44}/>
                    <div><h2 className="demo-title">Диалог</h2><p className="demo-note">{scenario.partner}</p></div>
                </div>
                <ol className="review-transcript">
                    {item.dialog?.map((t, i) => <li key={i}>
                        <span>{name}</span><p>{t.client}</p>
                        <span>{item.live ? "Ответ" : "Продавец"} {i + 1}</span><p tabIndex={-1} id={`answer-${i + 1}`}>{t.reply}</p>
                    </li>)}
                    {item.lastLine && <li><span>{name}</span><p>{item.lastLine}</p></li>}
                </ol>
            </section>
        </div>
    </>;
}

export function Practice() {
    const { workspace: { company }, actor, go, route, setupTask } = useSession();
    if (route.activity && route.voice !== undefined) return <TrainingDialog index={route.activity.index} voice={route.voice}/>;
    const selected = route.activity?.index;
    const list = company.scenarios.flatMap((scenario, index) =>
        selected === undefined || index === selected ? [{ scenario, index }] : []);
    return <>
        {route.activity && <Back onClick={() => go({ page: "practice" })}>Все тренировки</Back>}
        <Heading title={route.activity ? "Выберите формат" : "Практика"}>
            <button className="demo-control" onClick={() => go({ page: "reviews" })}><Icon name="message" size={16}/>Примеры переговоров</button>
        </Heading>
        <div className={route.activity ? "single-case" : "practice-grid"}>
            {list.map(({ scenario, index }) => {
                const [name, position] = scenario.partner.split(" · ");
                return <article className="demo-panel practice-card" key={scenario.title}>
                    <div className="case-person">
                        <Contact company={company.id} index={index} size={72}/>
                        <div><b>{name}</b><p className="demo-note capitalize">{position}</p></div>
                        <span className={`case-skill skill-${index}`}>{skills[index]}</span>
                    </div>
                    <h2>{scenario.title}</h2>
                    <p>{scenario.situation}</p>
                    <div className="case-goal"><b>Цель</b><p>{scenario.goal}</p></div>
                    <div className="mt-auto flex flex-wrap items-center justify-between gap-2">
                        <Channels index={index}/>
                        {actor.role !== "rep" && <button className="demo-link" onClick={() => setupTask({ kind: "call", index })}>Назначить</button>}
                    </div>
                </article>;
            })}
        </div>
        <p className="ai-disclosure">За клиента отвечает Codex Astra. В звонке доступны голос и субтитры, в чате — переписка. Используйте вымышленные данные.</p>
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
    const [tab, select] = useState(live.length ? "meeting" : "examples");
    if (review?.dialog && visible.includes(review)) return <div className="mx-auto max-w-[67rem] space-y-4">
        <Back onClick={() => go({ page: "reviews" })}>К разборам</Back>
        <Heading title={activityTitle(company, review)} note={`${dateTime(review.at)} · ${review.live ? review.channel === "voice" ? "Звонок" : "Чат" : "Учебный пример"}`}>
            <button className="demo-primary" onClick={() => go(destination({ kind: "call", index: review.index }))}>Тренироваться</button>
        </Heading>
        <ConversationReview item={review}/>
    </div>;
    return <>
        <Heading title="Разборы переговоров" note="Сравните, как меняется реакция клиента после разных ответов."/>
        <div className="flex flex-wrap gap-2">
            <button className="demo-control aria-pressed:border-ink!" aria-pressed={tab === "examples"} onClick={() => select("examples")}>Учебные примеры</button>
            <button className="demo-control aria-pressed:border-ink!" aria-pressed={tab === "meeting"} onClick={() => select("meeting")}>Эта встреча · {live.length}</button>
        </div>
        {tab === "examples" ? company.scenarios.map((scenario, index) => <section key={index} className="team-panel">
            <h2 className="demo-title">{scenario.title}</h2><p className="demo-note mt-1.5">{scenario.goal}</p>
            <div className="mt-4 grid gap-2 sm:grid-cols-2">{visible.filter(item => !item.live && item.index === index)
                .sort((a, b) => b.score - a.score).map(item => <ReviewLink item={item} key={item.memberId}/>)}</div>
        </section>) : <div className="team-panel space-y-2">{live.length ? live.map((item, i) => <ReviewLink item={item} key={i}/>)
            : <Empty icon="message" text="Пройдите тренировку в разделе «Практика», чтобы увидеть свой диалог."/>}</div>}
    </>;
}
