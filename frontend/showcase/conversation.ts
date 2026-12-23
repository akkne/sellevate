import type { Exchange, Scenario } from "./domain";
import { passingScore } from "./domain";

export function scoreDialog(dialog: Exchange[]): number {
    const checks = dialog.flatMap(turn => turn.passed);
    return checks.length ? Math.round(100 * checks.filter(Boolean).length / checks.length) : 0;
}

export function nextLine(scenario: Scenario, dialog: Exchange[]): string {
    const step = scenario.turns[dialog.length];
    if (!step) return scoreDialog(dialog) >= passingScore ? scenario.success : scenario.failure;
    const previous = dialog[dialog.length - 1];
    return previous && previous.passed.includes(false) && step.objection ? step.objection : step.client;
}

export function respond(scenario: Scenario, dialog: Exchange[], text: string): Exchange[] {
    const reply = text.trim();
    const step = scenario.turns[dialog.length];
    if (!step || !reply) return dialog;
    const passed = step.checks.map(([, test]) => test.test(reply));
    return [...dialog, { client: nextLine(scenario, dialog), reply, passed }];
}

export function sampleDialog(scenario: Scenario, success: boolean) {
    return scenario.turns.reduce<Exchange[]>((dialog, turn) =>
        respond(scenario, dialog, success ? turn.example : turn.mistake), []);
}
