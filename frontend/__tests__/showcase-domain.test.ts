import { describe, expect, it } from "vitest";
import { companies } from "@/showcase/data/organizations";
import { sampleDialog, nextLine, respond, scoreDialog } from "@/showcase/conversation";
import { blocks, examQuestions, lessonQuestion, lessons, optionsFor } from "@/showcase/course";
import { createWorkspace } from "@/showcase/history";
import { analytics, average, assignmentStatus, lessonProgress, lowest } from "@/showcase/metrics";
import { day, startOfPeriod } from "@/showcase/time";
import type { Attempt } from "@/showcase/domain";

const now = new Date(2026, 11, 23, 12).getTime();

it("не повторяет сотрудников и сохраняет структуру единственного курса", () => {
    expect(companies).toHaveLength(3);
    expect(new Set(companies.flatMap(company => company.names)).size).toBe(75);
    expect(blocks).toHaveLength(4);
    expect(lessons).toHaveLength(20);
});

it("начинает трёхмесячное окно в последнюю доступную дату месяца", () => {
    expect(startOfPeriod(new Date(2024, 4, 31).getTime(), "quarter")).toBe(new Date(2024, 1, 29).getTime());
    expect(startOfPeriod(new Date(2027, 0, 10).getTime(), "quarter")).toBe(new Date(2026, 9, 10).getTime());
    expect(startOfPeriod(now, 7)).toBe(day(now, -6));
    expect(average([])).toBeNull();
    expect(lowest([null, 100, 0, 60])).toBe(2);
    expect(lowest([null, null])).toBeNull();
});

describe.each(companies)("$name", (company) => {
    const workspace = createWorkspace(company, now);
    const { people, attempts, assignments } = workspace;
    it("собирает структуру и проверяемую историю за три месяца", () => {
        expect(people).toHaveLength(25);
        expect(people.filter(p => p.role === "coach")).toHaveLength(1);
        expect(people.filter(p => p.role === "director")).toHaveLength(1);
        expect(company.groups.map((_, i) => people.filter(p => p.squad === i).length)).toEqual([8, 8, 7]);
        expect(createWorkspace(company, now)).toEqual(workspace);
        expect(attempts.every(a => a.at <= now && a.at >= startOfPeriod(now, "quarter") &&
            a.score >= 0 && a.score <= 100 && people.some(p => p.id === a.memberId))).toBe(true);
        for (const person of people) {
            const mine = attempts.filter(a => a.memberId === person.id);
            expect(mine.some(a => a.at <= day(now, -80))).toBe(true);
            expect(mine.some(a => a.at >= day(now, -7))).toBe(true);
            const completed = lessonProgress(mine);
            for (const exam of mine.filter(a => a.kind === "exam")) {
                expect(lessonProgress(mine.filter(a => a.at < exam.at)).size).toBeGreaterThanOrEqual(Math.min(20, (exam.index + 1) * 5));
            }
            expect(completed.size).toBeGreaterThan(0);
        }
    });
    it("согласует типовые реплики и вопросы всех блоков", () => {
        expect(company.lessons.length).toBe(lessons.length);
        expect(company.scenarios.length).toBe(4);
        for (let i = 0; i <= 4; i++) expect(examQuestions(company, i)).toHaveLength(5);
        company.lessons.forEach(([, answer, test], index) => {
            expect(test.test(answer), answer).toBe(true);
            const question = lessonQuestion(company, index);
            const options = optionsFor(question, index);
            expect(options).toContain(question[1]);
            expect(new Set(options).size).toBe(3);
        });
    });
    it.each(company.scenarios)("реагирует на содержание разговора «$title»", scenario => {
        const strong = sampleDialog(scenario, true);
        const weak = sampleDialog(scenario, false);
        expect(strong.map(t => [t.reply, t.passed])).toEqual(strong.map(t => [t.reply, [true, true]]));
        expect(scoreDialog(strong)).toBe(100);
        expect(scoreDialog(weak)).toBeLessThan(50);
        expect(nextLine(scenario, strong)).toBe(scenario.success);
        expect(nextLine(scenario, weak)).toBe(scenario.failure);
        expect(weak[1].client).not.toBe(strong[1].client);
        expect(respond(scenario, [], "  ")).toEqual([]);
        expect(respond(scenario, strong, "Ещё")).toBe(strong);
    });
    it("получает все показатели из одного набора попыток", () => {
        for (const period of ["quarter", 30, 7] as const) {
            const result = analytics(workspace, period, null, now);
            expect(result.people.length).toBe(23);
            expect(result.people.flatMap(p => p.calls)).toHaveLength(result.calls.length);
            expect(result.trend.reduce((sum, p) => sum + p.count, 0)).toEqual(result.calls.length);
            expect(result.average).toBe(average(result.calls));
            expect(result.trend[0].start).toBe(startOfPeriod(now, period));
            expect(result.trend.at(-1)?.end).toBe(day(now, 1) - 1);
            const squad = analytics(workspace, period, 0, now);
            expect(squad.people).toHaveLength(8);
            expect(squad.people.every(row => row.person.squad === 0)).toBe(true);
        }
    });
    it("не засчитывает старые попытки, другую задачу или чужой результат", () => {
        const task = assignments[0];
        const actor = people[3].id;
        const pass: Attempt = { kind: "call", index: 0, memberId: actor, score: 83, at: now };
        const before = [...attempts, { ...pass, memberId: people[4].id }, { ...pass, at: task.created - 1 },
            { ...pass, index: 2 }];
        expect(assignmentStatus(task, actor, before, now).best).toBeNull();
        expect(assignmentStatus(task, actor, [...before, { ...pass, score: 67 }], now).label).toBe("Повторить");
        expect(assignmentStatus(task, actor, [...before, pass], now).complete).toBe(true);
        expect(assignmentStatus(task, actor, before, task.due + 1).overdue).toBe(true);
    });
});

it("отделяет сроки, пересдачи и обязательный порог задания от цели обычной тренировки", () => {
    const ws = createWorkspace(companies[0], now);
    const task = { ...ws.assignments[0], threshold: 100 };
    const memberId = task.members[0];
    const record = (at: number, score: number): Attempt => ({ memberId, at, score, kind: "call", index: 0 });
    const good = record(task.created + 1, 83);
    const complete = record(task.due, 100);
    const late = record(task.due + 10, 100);
    expect(assignmentStatus(task, memberId, [good], now).label).toBe("Повторить");
    expect(assignmentStatus(task, memberId, [late, good], late.at).label).toBe("Сдано позже срока");
    expect(assignmentStatus(task, memberId, [late, good, complete], late.at).label).toBe("Выполнено");
    expect(assignmentStatus(task, memberId, [complete, good], task.due).best).toBe(100);
});

it("даёт независимые показатели в начале года, на границах месяцев и после повторов", () => {
    for (const at of [new Date(2026, 0, 1), new Date(2028, 4, 31), new Date(2027, 11, 31)]) {
        const time = at.getTime();
        const workspaces = companies.map(company => createWorkspace(company, time));
        const owners = new Set(workspaces.flatMap(w => w.people.map(p => p.id)));
        expect(owners.size).toBe(75);
        for (const workspace of workspaces) {
            const result = analytics(workspace, "quarter", null, time);
            expect(result.trained).toBe(23);
            expect(result.trend.every(point => point.count > 0)).toBe(true);
            expect(new Set(result.people.map(row => row.score)).size).toBeGreaterThan(10);
            expect(workspace.attempts.filter(a => a.dialog)).toHaveLength(8);
            for (const [index] of workspace.company.scenarios.entries()) {
                const variants = workspace.attempts.filter(a => a.dialog && a.index === index);
                expect(variants).toHaveLength(2);
                const expected = [false, true].map(good => scoreDialog(sampleDialog(workspace.company.scenarios[index], good)));
                expect(variants.map(a => a.score).sort((a, b) => a - b)).toEqual(expected);
            }
            const extras = workspace.people.slice(0, 2).map(p => ({
                kind: "call" as const, score: 0, memberId: p.id, index: 1, at: time,
            }));
            const updated = analytics({ ...workspace, attempts: [...extras, ...workspace.attempts] }, "quarter", null, time);
            expect(updated.calls.length).toBe(result.calls.length);
            expect(updated.average).toBe(result.average);
        }
    }
});

it("не принимает числа с лишними цифрами за доставку и не путает участников со сроком", () => {
    const price = companies[0].scenarios[0];
    const intro = respond(price, [], price.turns[0].example);
    expect(respond(price, intro, "11200 за рейс, 6600 всего.")[1].passed).toEqual([false, false]);
    expect(respond(price, intro, "Рейс 12 000 рублей, итого от 66 000.")[1].passed).toEqual([true, true]);
    const address = companies[1].scenarios[0];
    const ready = sampleDialog(address, true).slice(0, 2);
    expect(respond(address, ready, "Нужно согласовать участников.")[2].passed).toEqual([true, false]);
});
