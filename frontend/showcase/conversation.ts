import type { Review, Scenario } from "./domain";

export function scoreOf(review: Review) {
    return Math.round(100 * review.criteria.filter(c => c.met).length / review.criteria.length);
}

// Editorial examples for the course and pre-existing history only. Active
// conversations and their assessments always come from the server.
export function teachingExample(scenario: Scenario, good: boolean) {
    const review: Review = {
        summary: good ? "Клиент подтвердил следующий шаг." : "Клиент завершил переговоры без договорённости.",
        next: good ? scenario.goal : scenario.turns[0].advice,
        criteria: scenario.turns.flatMap((step, i) => step.checks.map(() => ({
            met: good, turn: i + 1, reason: good ? step.example : step.advice,
        }))),
    };
    return {
        dialog: scenario.turns.map(step => ({ client: step.client, reply: good ? step.example : step.mistake })),
        lastLine: good ? scenario.success : scenario.failure,
        review, score: scoreOf(review),
    };
}
