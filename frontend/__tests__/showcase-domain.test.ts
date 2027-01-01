import { describe, expect, it } from "vitest";
import { companies } from "@/showcase/data/organizations";
import { scoreOf, teachingExample } from "@/showcase/conversation";
import { library, playbooks, relatedScript } from "@/showcase/knowledge";
import { rates, estimate } from "@/showcase/data/quotes";
import { forms } from "@/showcase/data/forms";
import { briefs } from "@/showcase/data/briefs";
import { Meeting, idleLimit, locate, position } from "@/showcase/meeting";
import { launchScreen, startPage } from "@/showcase/session";
import { blocks, examQuestions, lessonQuestion, lessons, optionsFor } from "@/showcase/course";
import { createWorkspace } from "@/showcase/history";
import { analytics, average, assignmentStatus, lessonProgress, lowest, trainingTarget } from "@/showcase/metrics";
import { day, startOfPeriod } from "@/showcase/time";
import type { Attempt } from "@/showcase/domain";

const now = new Date(2026, 11, 23, 12).getTime();

it("открывает только разделы доступной роли, без автоматического звонка и действий", () => {
    const { workspaces } = new Meeting(now);
    for (const [industry, ws] of workspaces.entries()) {
        for (const role of ["director", "coach", "rep"] as const) {
            const base = `?company=${ws.company.id}&role=${role}`;
            const screen = launchScreen(workspaces, base);
            expect(screen?.industry).toBe(industry);
            expect(screen?.actor.role).toBe(role);
            expect(screen?.route.page).toBe(startPage(role));
            expect(launchScreen(workspaces, base + "&page=practice&voice=true&index=1")?.route).toEqual({ page: "practice" });
        }
    }
    for (const search of ["", "?company=other", "?company=homes&role=admin", "?company=homes&role=rep&page=team",
        "?company=homes&role=coach&page=overview", "?company=homes&page=reset"]) {
        expect(launchScreen(workspaces, search)).toBeUndefined();
    }
});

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
        company.lessons.forEach((example, index) => {
            expect(example).toHaveLength(2);
            expect(example.every(text => typeof text === "string" && text.length > 0)).toBe(true);
            const question = lessonQuestion(company, index);
            const options = optionsFor(question, index);
            expect(options).toContain(question[1]);
            expect(new Set(options).size).toBe(3);
        });
    });
    it.each(company.scenarios)("согласует учебные примеры и критерии «$title»", scenario => {
        const strong = teachingExample(scenario, true);
        const weak = teachingExample(scenario, false);
        expect(strong.score).toBe(100);
        expect(weak.score).toBe(0);
        expect(strong.lastLine).toBe(scenario.success);
        expect(weak.lastLine).toBe(scenario.failure);
        expect(strong.dialog).not.toEqual(weak.dialog);
        expect(strong.review.criteria).toHaveLength(6);
        expect(new Set(scenario.turns.flatMap(s => s.checks)).size).toBe(6);
        strong.review.criteria[4].met = false;
        expect(scoreOf(strong.review)).toBe(83);
    });
    it("связывает все материалы одной организации с существующей практикой", () => {
        const articles = library(company);
        expect(articles).toHaveLength(25);
        expect(new Set(articles.map(a => a.key)).size).toBe(25);
        expect(articles.every(a => a.title && a.excerpt && a.paragraphs.length >= 2)).toBe(true);
        expect(briefs[company.id].length).toBe(4);
        for (const [i] of company.scenarios.entries()) {
            const script = playbooks[company.id][relatedScript(company, i)];
            expect(script.related[3]).toBe(i);
        }
        for (const script of playbooks[company.id]) {
            const [product, guide, rule, training] = script.related;
            expect(company.products[product] && company.guides[guide] && company.rules[rule] && company.scenarios[training]).toBeDefined();
            expect(script.branches.length).toBeGreaterThanOrEqual(2);
            expect(script.discover.length).toBe(3);
        }
        for (const [i, price] of rates[company.id].entries()) {
            const [script, guide, form] = price.links;
            expect(company.products[i] && playbooks[company.id][script] && company.guides[guide] && forms[company.id][form]).toBeDefined();
            const numbers = price.fields.map(field => field[1]);
            expect(estimate(price, numbers)?.sum).toBeGreaterThan(0);
            expect(estimate(price, [NaN])).toBeNull();
            expect(estimate(price, numbers.map(() => -1))).toBeNull();
        }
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
            expect(result.trend.every(point => (point.score === null) === (point.count === 0))).toBe(true);
            expect(new Set(result.people.map(row => row.score)).size).toBeGreaterThan(10);
            expect(workspace.attempts.filter(a => a.dialog)).toHaveLength(8);
            for (const [index] of workspace.company.scenarios.entries()) {
                const variants = workspace.attempts.filter(a => a.dialog && a.index === index);
                expect(variants).toHaveLength(2);
                const expected = [false, true].map(good => teachingExample(workspace.company.scenarios[index], good).score);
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


it("считает минимумы, объёмный вес, годовые лицензии и группы", () => {
    expect(estimate(rates.freight[0], [1])?.sum).toBe(36000);
    expect(estimate(rates.freight[0], [3])!.sum + estimate(rates.freight[4], [1])!.sum).toBe(66000);
    expect(estimate(rates.freight[0], [11])).toBeNull();
    expect(estimate(rates.freight[2], [6, .001])?.sum).toBe(29250);
    expect(estimate(rates.freight[2], [60, .24])?.sum).toBe(39000);
    expect(estimate(rates.freight[2], [60, .6])?.sum).toBe(65000);
    expect(estimate(rates.homes[0], [60000000])?.sum).toBe(900000);
    expect(estimate(rates.homes[0], [15000000])?.sum).toBe(600000);
    expect(estimate(rates.homes[1], [30000000])?.sum).toBe(900000);
    expect(estimate(rates.homes[2], [450000])?.sum).toBe(315000);
    expect(estimate(rates.software[0], [24])).toBeNull();
    expect(estimate(rates.software[0], [50])!.sum + estimate(rates.software[2], [1])!.sum).toBe(870000);
    expect(estimate(rates.software[1], [140])?.sum).toBe(3528000);
    expect(estimate(rates.software[4], [18])?.sum).toBe(180000);
    expect(estimate(rates.software[4], [12.5])).toBeNull();
});

it("восстанавливает из вкладки только свою компанию, попытки и задания, сбрасывает после простоя", () => {
    const meeting = new Meeting(now);
    const workspace = meeting.workspaces[1];
    const actor = workspace.people[3];
    const practice = {
        ...workspace.attempts.find(a => a.dialog)!, memberId: actor.id, at: now, live: true,
    };
    workspace.attempts.unshift(practice);
    workspace.assignments.unshift({ ...workspace.assignments[0], id: "task-1", created: now });
    sessionStorage.setItem("other", "safe");
    meeting.store("homes-3/draft", "Текст");
    meeting.enter(actor.id, { page: "reviews", review: practice }, meeting.workspaces);
    const later = Meeting.resume(now + idleLimit - 1);
    expect(later.initial?.industry).toBe(1);
    expect(later.initial?.route.review).toEqual(practice);
    expect(later.data.drafts["homes-3/draft"]).toBe("Текст");
    expect(later.workspaces[1].assignments[0].id).toBe("task-1");
    expect(later.workspaces[2].attempts.some(a => a.live)).toBe(false);
    expect(locate(later.workspaces, position(actor.id, { page: "overview" }))).toBeUndefined();
    expect(locate(later.workspaces, position("homes-0", { page: "team", member: "software-1" }))).toBeUndefined();
    const reset = Meeting.resume(now + idleLimit);
    expect(reset.initial).toBeUndefined();
    expect(reset.data.drafts).toEqual({});
    expect(reset.workspaces[1].assignments).toHaveLength(3);
    expect(reset.workspaces[1].attempts.some(item => item.live)).toBe(false);
    expect(sessionStorage.getItem("other")).toBe("safe");
    sessionStorage.removeItem("other");
});

it("после очистки не восстанавливает старую встречу при отложенной записи", () => {
    const first = new Meeting(now);
    first.store("old", "session");
    first.clear();
    first.save();
    expect(Meeting.resume(now + 100).data.drafts).toEqual({});
});

it("показывает в разборе порог задания на момент попытки, даже если его закрыли позже", () => {
    const workspace = createWorkspace(companies[1], now);
    const actor = workspace.people[3];
    const task = { ...workspace.assignments[0], threshold: 100, created: now };
    workspace.assignments.unshift(task);
    const practice = { kind: "call" as const, index: 0, memberId: actor.id, score: 83, at: now + 2 };
    expect(trainingTarget(workspace, practice, actor.id, now - 1)).toBe(80);
    workspace.attempts.unshift(practice);
    expect(trainingTarget(workspace, practice, actor.id)).toBe(100);
    expect(trainingTarget(workspace, practice, workspace.people[14].id)).toBe(80);
    workspace.attempts.unshift({ ...practice, at: now + 3, score: 100 });
    expect(trainingTarget(workspace, practice, actor.id, now + 2)).toBe(100);
    expect(trainingTarget(workspace, practice, actor.id, now + 3)).toBe(100);
    expect(trainingTarget(workspace, practice, actor.id)).toBe(80);
});
