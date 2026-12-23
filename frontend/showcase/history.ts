import { sampleDialog, scoreDialog } from "./conversation";
import { roster } from "./data/organizations";
import type { Assignment, Attempt, Company, Person, Workspace } from "./domain";
import { day, spanDays, startOfPeriod } from "./time";

function sequence(seed: number) {
    let n = seed;
    return () => {
        n = Math.imul(1664525, n) + 1013904223 >>> 0;
        return n / 4294967296;
    };
}

function history(company: Company, person: Person, index: number, now: number): Attempt[] {
    const random = sequence(company.seed * 101 + index * 137);
    const days = spanDays(startOfPeriod(now, "quarter"), now);
    const strength = index < 2 ? .82 : index === 3 ? .5 : .48 + random() * .32;
    const cases = company.id === "freight" ? [.06, -.03, .04, -.12]
        : company.id === "homes" ? [.07, .04, -.11, -.02] : [.03, -.12, .03, -.04];
    const attempts: Attempt[] = [];
    const marks = (probability: number, count: number) => {
        const passed = Array.from({ length: count }, () => random() < probability).filter(Boolean).length;
        return Math.round(100 * passed / count);
    };
    let lesson = 0;
    let exam = 0;
    let nextLesson = 1 + index % 4;
    let nextCall = index % 3;
    let call = index % 4;
    const pace = index < 2 ? 2 : 2 + Math.floor(random() * 4);
    for (let elapsed = 0; elapsed < days; elapsed++) {
        const offset = elapsed - days;
        const probability = strength + elapsed / days * .19;
        const at = day(now, offset, 9 + index % 3, 5 + Math.floor(random() * 50));
        const weekday = new Date(at).getDay();
        if (weekday === 0 || weekday === 6) continue;
        if (elapsed >= nextLesson) {
            if ((lesson >= (exam + 1) * 5 || lesson === 20) && exam <= 4) {
                const score = marks(probability + .08, 5);
                attempts.push({ memberId: person.id, at, score, kind: "exam", index: exam++ });
                nextLesson = elapsed + 1;
            } else if (lesson < 20) {
                const score = marks(probability + .15, 2);
                attempts.push({ memberId: person.id, at, score, kind: "lesson", index: lesson });
                if (score === 100) lesson++;
                nextLesson = elapsed + (score === 100 ? pace : 1);
            }
        }
        if (elapsed >= nextCall) {
            // Group leads have extra practice in the team's most difficult situation.
            const coached = index >= 2 && (index - 2) % 8 === 0 && cases[call] < -.1;
            const score = marks(probability + cases[call] + (person.squad === 1 ? .03 : 0) + (coached ? .22 : 0), 6);
            attempts.push({
                memberId: person.id, at: day(now, offset, 14 + index % 4, Math.floor(random() * 60)),
                score, kind: "call", index: call,
            });
            call = (call + 1) % 4;
            nextCall = elapsed + 1 + Math.floor(random() * 4);
        }
    }
    return attempts;
}

export function createWorkspace(company: Company, now: number): Workspace {
    const people = roster(company);
    const attempts = people.flatMap((person, i) => history(company, person, i, now));
    company.scenarios.forEach((scenario, index) => {
        for (const good of [true, false]) {
            const dialog = sampleDialog(scenario, good);
            const member = people[2 + index * 5 + (good ? 0 : 1)];
            attempts.push({
                memberId: member.id, at: day(now, -2 - index, good ? 12 : 13, 35),
                kind: "call", index, score: scoreDialog(dialog), dialog,
            });
        }
    });
    const sales = people.filter(p => p.role === "rep");
    const assignments: Assignment[] = [
        {
            id: "opening", author: people[0].id, members: sales.filter(p => p.squad === 0).map(p => p.id),
            kind: "call", index: 0, threshold: 80, created: day(now), due: day(now, 4) - 1,
        },
        {
            id: "discovery", author: people[1].id, members: sales.map(p => p.id),
            kind: "call", index: 1, threshold: 80, created: day(now, -16), due: day(now, 3) - 1,
        },
        {
            id: "proposal", author: people[0].id, members: sales.filter(p => p.squad !== 0).map(p => p.id),
            kind: "call", index: 2, threshold: 80, created: day(now, -34), due: day(now, -12) - 1,
        },
    ];
    return { company, people, attempts: attempts.sort((a, b) => b.at - a.at), assignments };
}
