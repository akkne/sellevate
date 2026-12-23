import { useEffect, useRef, useState } from "react";
import { Icon } from "@/shared/components/icon";
import { forms } from "../data/forms";
import { estimate, number, rates } from "../data/quotes";
import { download, materialRoute, playbooks, workingCopy, type Material } from "../knowledge";
import { useCheckpoint, useSession } from "../session";

export function CopyText({ value }: { value: string }) {
    const [status, update] = useState("");
    const timeout = useRef(0);
    useEffect(() => () => window.clearTimeout(timeout.current), []);
    return <button className="demo-link" onClick={async () => {
        try {
            await navigator.clipboard.writeText(value);
            update("Скопировано");
        } catch { update("Выделите и скопируйте текст"); }
        window.clearTimeout(timeout.current);
        timeout.current = window.setTimeout(() => update(""), 3000);
    }}><Icon name="link" size={16}/><span role="status">{status || "Скопировать"}</span></button>;
}

function List({ title, items, itemKey }: { title: string; items: string[]; itemKey: string }) {
    const [marked, check] = useCheckpoint<number[]>(`check/${itemKey}`, []);
    return <section className="kb-checks">
        <h2>{title}<span>{marked.length} из {items.length}</span></h2>
        {items.map((step, index) => <label key={index}>
            <input type="checkbox" checked={marked.includes(index)} onChange={event => {
                check(event.target.checked ? [...marked, index] : marked.filter(i => i !== index));
            }}/>
            <span>{step}</span>
        </label>)}
    </section>;
}

export function Calculator({ index }: { index: number }) {
    const { workspace: { company } } = useSession();
    const [title, rate, , , boundary] = company.products[index];
    const pricing = rates[company.id][index];
    const [values, edit] = useCheckpoint(`quote/${index}`, pricing.fields.map(([, initial]) => String(initial)));
    const quote = estimate(pricing, values.map(Number));
    const total = quote ? `${rate.startsWith("от ") ? "от " : ""}${number(quote.sum)} ₽` : "—";

    function save() {
        if (!quote) return;
        const rows = [
            ["Sellevate", "Синтетические данные"], ["Компания", company.name], ["Услуга", title], ["Тариф", rate],
            ...pricing.fields.map(([label], i) => [label, number(Number(values[i]))]),
            ["Формула", quote.calculation], ["Ориентир, ₽", String(quote.sum)], ["Границы", pricing.unit],
            ["Оговорки", boundary], ["Условия", pricing.block], ["Статус", "Учебный расчёт. Не является предложением."],
        ];
        download(`Расчёт — ${title}`, rows.map(row => row.map(s => `"${s.replaceAll('"', '""')}"`).join(";")).join("\r\n"), true);
    }
    return <section className="quote-panel demo-panel">
        <h2>Расчёт стоимости</h2>
        <p>{rate}</p>
        {pricing.fields.map(([label, , min, max, step = 1], i) => <label key={label}>
            <span>{label}</span>
            <input className="demo-input" type="number" step={step} min={min} max={max} inputMode={step < 1 ? "decimal" : "numeric"}
                value={values[i]} onChange={event => edit(values.map((v, j) => i === j ? event.target.value : v))}/>
            <small>От {number(min)} до {number(max)}{step < 1 && ` с шагом ${step.toLocaleString("ru-RU")}`}</small>
        </label>)}
        <output aria-live="polite">
            <b>{total}</b><span>{pricing.unit}</span>
            {quote ? <small>{quote.calculation}</small> : <small role="alert">Проверьте границы и шаг расчёта.</small>}
        </output>
        <button className="demo-primary" onClick={save} disabled={!quote}>
            <Icon name="arrow-up" className="rotate-180" size={16}/>Скачать расчёт CSV
        </button>
    </section>;
}

export function FormEditor({ index }: { index: number }) {
    const { workspace: { company } } = useSession();
    const form = forms[company.id][index];
    const samples = form.fields.map(([, sample]) => sample);
    const [values, edit] = useCheckpoint(`worksheet/${index}`, samples);
    const [confirm, ask] = useState(false);
    const text = workingCopy(company, form.title, [
        ...form.fields.map(([label], i) => `${label}\n${values[i].trim() || "Уточнить"}`), form.review,
    ]);
    return <>
        <div className="form-actions">
            <button className="demo-primary" onClick={() => download(form.title, text)}>
                <Icon name="arrow-up" className="rotate-180" size={16}/>Скачать шаблон</button>
            <CopyText value={text}/>
            {confirm ? <>
                <button className="demo-link" onClick={() => { edit(samples); ask(false); }}>Заменить изменения примером</button>
                <button className="demo-link" onClick={() => ask(false)}>Отмена</button>
            </> : <button className="demo-link" onClick={() => ask(true)}>Вернуть пример</button>}
        </div>
        <p className="demo-note">Вносите только вымышленные сведения. Ваши правки сохраняются в этой вкладке до конца встречи.</p>
        {form.fields.map(([label], i) => <label key={label} className="form-row">
            <span>{label}</span>
            <textarea className="demo-input" rows={3} maxLength={700} value={values[i]}
                onChange={event => edit(values.map((v, j) => i === j ? event.target.value : v))}/>
        </label>)}
        <div className="kb-callout"><h2>Перед отправкой</h2><p>{form.review}</p></div>
    </>;
}

function Phrase({ quote }: { quote: string }) {
    return <div className="script-phrase"><blockquote>«{quote}»</blockquote><CopyText value={quote}/></div>;
}

function Script({ index }: { index: number }) {
    const { workspace: { company } } = useSession();
    const book = playbooks[company.id][index];
    const [active, choose] = useState(0);
    const [, action, response] = book.branches[active];
    return <>
        <h2>Начало разговора</h2><Phrase quote={book.opener}/>
        <h2>Что выяснить</h2>
        <ol className="script-questions">{book.discover.map(question => <li key={question}>{question}</li>)}</ol>
        <section className="decision-tree">
            <h2>Как реагирует клиент</h2>
            <div className="flex flex-wrap gap-2" role="group" aria-label="Реакция клиента">
                {book.branches.map(([condition], i) => <button key={i} aria-pressed={i === active}
                    className="demo-control" onClick={() => choose(i)}>{condition}</button>)}
            </div>
            <div aria-live="polite" className="active-branch">
                <p>{action}</p><Phrase quote={response}/>
            </div>
        </section>
        <h2>Договорённость</h2><Phrase quote={book.close}/>
        <h2>Что записать в CRM</h2><p>{book.crm}</p>
        <h2>Письмо по итогам</h2><Phrase quote={book.followUp}/>
    </>;
}

export function Article({ item }: { item: Material }) {
    const { workspace: { company }, go } = useSession();
    const { category, index } = item;
    if (category === 4) return <FormEditor index={index}/>;
    if (category === 2) return <Script index={index}/>;
    if (category === 3) {
        const [, avoid, replace] = company.rules[index];
        return <>
            <section className="rule-risk"><h2>Рискованная фраза</h2><p>«{avoid}»</p></section>
            <h2>Как сказать точнее</h2><Phrase quote={replace}/>
            <h2>Где применить</h2>
            {playbooks[company.id].map((book, i) => book.related[2] === index && <button className="kb-reference" key={i}
                onClick={() => go(materialRoute(2, i))}><span>{book.title}</span><Icon name="arrow-right" size={16}/></button>)}
        </>;
    }
    if (category === 1) return <List itemKey={item.key} title="Порядок действий" items={item.paragraphs}/>;
    const [, , , scope, boundary] = company.products[index];
    const extra = rates[company.id][index];
    return <>
        <h2>Что входит</h2><p>{scope}</p>
        <h2>Что получит клиент</h2><p>{extra.delivery}</p>
        <List title="До предложения" items={extra.inputs} itemKey={item.key}/>
        <h2>Что согласовать отдельно</h2><p>{boundary}</p>
        <div className="kb-callout"><h2>Ограничение</h2><p>{extra.block}</p></div>
    </>;
}
