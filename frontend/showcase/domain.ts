export type Industry = "freight" | "homes" | "software";
export type Role = "director" | "coach" | "rep";
export type Activity = { kind: "call" | "lesson" | "exam"; index: number };
export type Period = 7 | 30 | "quarter";

export interface Person {
    id: string;
    name: string;
    role: Role;
    title: string;
    squad: number | null;
}

export type Product = [name: string, rate: string, fit: string, scope: string, boundary: string];
export type Guide = [title: string, summary: string, ...steps: string[]];
export type Rule = [title: string, avoid: string, replace: string, reason: string];
export type Example = [client: string, reply: string, signal: RegExp];
export type Question = [prompt: string, correct: string, other: string, wrong: string, explanation: string];
export type Check = [label: string, signal: RegExp];

export interface Turn {
    client: string;
    objection?: string;
    example: string;
    mistake: string;
    checks: [Check, Check];
    advice: string;
}

export interface Scenario {
    title: string;
    partner: string;
    situation: string;
    goal: string;
    turns: [Turn, Turn, Turn];
    success: string;
    failure: string;
}

export interface Company {
    id: Industry;
    seed: number;
    name: string;
    sector: string;
    description: string;
    job: string;
    groups: [name: string, responsibility: string][];
    names: string[];
    products: Product[];
    guides: Guide[];
    rules: Rule[];
    scenarios: Scenario[];
    lessons: Example[];
    exam: Question[];
}

export interface Exchange {
    client: string;
    reply: string;
    passed: boolean[];
}

export interface Attempt extends Activity {
    memberId: string;
    at: number;
    score: number;
    dialog?: Exchange[];
    live?: boolean;
}

export interface Assignment extends Activity {
    id: string;
    author: string;
    members: string[];
    created: number;
    due: number;
    threshold: number;
}

export interface Workspace {
    company: Company;
    people: Person[];
    attempts: Attempt[];
    assignments: Assignment[];
}

export const roles: Record<Role, string> = {
    director: "Руководитель отдела продаж",
    coach: "Специалист по обучению",
    rep: "Сотрудник",
};

export const skills = ["Разговор", "Потребности", "Предложение", "Следующий шаг"];
export const activityNames = { call: "Тренировка", lesson: "Урок", exam: "Экзамен" };
export const passingScore = 80;
export const sameActivity = (a: Activity, b: Activity) => a.kind === b.kind && a.index === b.index;
export const blockOf = (activity: Activity) => activity.kind === "lesson" ? Math.floor(activity.index / 5) : activity.index;
