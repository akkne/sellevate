import type { Company, Industry } from "./domain";
import { forms } from "./data/forms";
import { rates } from "./data/quotes";
import { freightScripts } from "./data/scripts/freight";
import { homesScripts } from "./data/scripts/homes";
import { softwareScripts } from "./data/scripts/software";
import type { Playbook } from "./data/scripts/types";

export const playbooks: Record<Industry, Playbook[]> = { freight: freightScripts, homes: homesScripts, software: softwareScripts };
export const sections = ["Каталог", "Инструкции", "Скрипты продаж", "Правила общения", "Шаблоны"];
export const kindNames = ["Услуга", "Инструкция", "Скрипт", "Правило", "Шаблон"];
export interface Material {
    key: string;
    title: string;
    excerpt: string;
    category: number;
    index: number;
    paragraphs: string[];
}

export function library(company: Company): Material[] {
    const { id } = company;
    return [
        company.products.map(([title, rate, fit, scope, boundary], index) => {
            const extra = rates[id][index];
            return { title, excerpt: fit, paragraphs: [rate, scope, boundary, ...extra.inputs, extra.delivery, extra.block] };
        }),
        company.guides.map(([title, excerpt, ...paragraphs]) => ({ title, excerpt, paragraphs })),
        playbooks[id].map(book => ({
            title: book.title, excerpt: book.use, paragraphs: [
                "Начало разговора", book.opener, "Вопросы", ...book.discover, "Варианты развития",
                ...book.branches.flatMap(([label, how, say]) => [label, how, `«${say}»`]),
                "Договорённость", book.close, "В CRM", book.crm, "Письмо по итогам", book.followUp,
            ],
        })),
        company.rules.map(([title, avoid, replace, reason]) => ({
            title, excerpt: reason, paragraphs: [`Избегайте фразы «${avoid}»`, `Подходящая формулировка — «${replace}»`],
        })),
        forms[id].map(form => ({
            title: form.title, excerpt: form.use, paragraphs: [...form.fields.map(([label, text]) => `${label}\n${text}`), form.review],
        })),
    ].flatMap((resources, category) => resources.map((resource, index) => ({
        ...resource, category, index, key: `${category}-${index}`,
    })));
}

export function relatedScript(company: Company, scenario: number) {
    // Primary coaching material for each of the four case goals.
    const suggested = { homes: [1, 2, 3, 6], freight: [1, 2, 3, 5], software: [0, 1, 3, 4] };
    return suggested[company.id][scenario];
}

export function materialRoute(category: number, index: number) {
    return { page: "library" as const, category, material: `${category}-${index}` };
}

export function workingCopy(company: Company, title: string, lines: string[]) {
    return [`${company.name}  /  ${title}`, "Демонстрация Sellevate. Синтетические данные.", ...lines].join("\n\n");
}

export function download(title: string, body: string, csv = false) {
    const url = URL.createObjectURL(new Blob(["\ufeff", body], { type: csv ? "text/csv;charset=utf-8" : "text/plain;charset=utf-8" }));
    const anchor = document.createElement("a");
    anchor.download = `Sellevate — ${title}.${csv ? "csv" : "txt"}`;
    anchor.href = url;
    anchor.click();
    window.setTimeout(() => URL.revokeObjectURL(url), 1500);
}
