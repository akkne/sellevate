import { passingScore, sameActivity, type Activity, type Assignment, type Attempt, type Period, type Person, type Workspace } from "./domain";
import { day, spanDays, startOfPeriod } from "./time";

export function average(attempts: Attempt[]): number | null {
    if (!attempts.length) return null;
    return Math.round(attempts.reduce((sum, item) => sum + item.score, 0) / attempts.length);
}

export const percent = (value: number | null) => value === null ? "—" : `${value}%`;
export const scoreBySkill = (calls: Attempt[]) =>
    [0, 1, 2, 3].map(index => average(calls.filter(attempt => attempt.index === index)));

export function lowest(scores: (number | null)[]) {
    let result: number | null = null;
    for (const [index, score] of scores.entries()) {
        if (score !== null && (result === null || score < scores[result]!)) result = index;
    }
    return result;
}

export function series(calls: Attempt[], now: number, period: Period, byDay = false) {
    const from = startOfPeriod(now, period);
    const days = spanDays(from, now) + 1;
    const steps = byDay ? days : period === 7 ? 7 : period === 30 ? 15 : 31;
    return Array.from({ length: steps }, (_, i) => {
        const start = day(from, Math.floor(i * days / steps));
        const until = day(from, Math.floor((i + 1) * days / steps));
        const sample = calls.filter(item => item.at >= start && item.at < until);
        return { start, end: until - 1, score: average(sample), count: sample.length };
    });
}

export function lessonProgress(attempts: Attempt[]) {
    return new Set(attempts.filter(item => item.kind === "lesson" && item.score === 100).map(item => item.index));
}

export function assignmentStatus(task: Assignment, memberId: string, attempts: Attempt[], now: number) {
    const relevant = attempts.filter(item => task.members.includes(memberId) && item.memberId === memberId &&
        sameActivity(task, item) && item.at >= task.created);
    const best = relevant.length ? Math.max(...relevant.map(item => item.score)) : null;
    const complete = best !== null && best >= task.threshold;
    const late = complete && !relevant.some(item => item.score >= task.threshold && item.at <= task.due);
    const overdue = !complete && task.due < now;
    const label = complete ? late ? "Сдано позже срока" : "Выполнено"
        : overdue ? "Просрочено" : best !== null ? "Повторить" : "К выполнению";
    return { complete, overdue, best, label };
}

export function trainingTarget(workspace: Workspace, item: Activity, memberId: string, at = Infinity) {
    const previous = workspace.attempts.filter(attempt => attempt.at < at);
    const targets = workspace.assignments.filter(task => task.created <= at && task.members.includes(memberId) &&
        sameActivity(task, item) && !assignmentStatus(task, memberId, previous, at).complete);
    return Math.max(passingScore, ...targets.map(task => task.threshold));
}

export function summarize(person: Person, attempts: Attempt[]) {
    const mine = attempts.filter(item => item.memberId === person.id);
    const calls = mine.filter(item => item.kind === "call");
    const exams = mine.filter(item => item.kind === "exam");
    return { person, attempts: mine, calls, exams, skills: scoreBySkill(calls), score: average(calls) };
}

export function analytics(workspace: Workspace, period: Period, squad: number | null, now: number) {
    const from = startOfPeriod(now, period);
    const staff = workspace.people.filter(p => p.role === "rep" && (squad === null || p.squad === squad));
    const ids = new Set(staff.map(p => p.id));
    const attempts = workspace.attempts.filter(a => a.at >= from && a.at <= now && ids.has(a.memberId));
    const calls = attempts.filter(a => a.kind === "call");
    const people = staff.map(person => summarize(person, attempts));
    const exams = attempts.filter(a => a.kind === "exam");
    const skills = scoreBySkill(calls);
    return {
        from, now, people, calls, exams, skills, weak: lowest(skills), average: average(calls),
        trained: people.filter(p => p.calls.length > 0).length,
        trend: series(calls, now, period),
        lessons: attempts.filter(a => a.kind === "lesson"),
    };
}

export type Summary = ReturnType<typeof analytics>;
