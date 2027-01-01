import type { Period } from "./domain";

export const shortDate = (at: number) => new Date(at).toLocaleDateString("ru-RU", { day: "numeric", month: "short" });
export const longDate = (at: number) => new Date(at).toLocaleDateString("ru-RU", { day: "numeric", month: "long", year: "numeric" });
export const dateTime = (at: number) => new Date(at).toLocaleString("ru-RU", { day: "numeric", month: "short", hour: "2-digit", minute: "2-digit" });

export function day(at: number, offset = 0, hour = 0, minute = 0): number {
    const date = new Date(at);
    date.setDate(date.getDate() + offset);
    return date.setHours(hour, minute, 0, 0);
}

export function startOfPeriod(now: number, period: Period): number {
    if (period !== "quarter") return day(now, 1 - period);
    const date = new Date(now);
    const last = new Date(date.getFullYear(), date.getMonth() - 2, 0);
    return new Date(last.getFullYear(), last.getMonth(), Math.min(date.getDate(), last.getDate())).getTime();
}

export function spanDays(start: number, end: number) {
    return Math.round((day(end) - day(start)) / 86_400_000);
}

export const periods = [
    { value: 7, label: "7 дней" }, { value: 30, label: "30 дней" }, { value: "quarter", label: "3 месяца" },
] as const;
