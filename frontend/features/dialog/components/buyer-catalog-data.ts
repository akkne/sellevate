import type { BuyerLibrary, BuyerPersona, BuyerScenario } from "../hooks/use-dialog";
import { findPersonaExample, matchesScenario } from "../hooks/use-buyer-library";

export type CatalogEntry =
    | { kind: "persona"; item: BuyerPersona; example: number; cases: BuyerScenario[] }
    | { kind: "scenario"; item: BuyerScenario; owner?: BuyerPersona };

export type Choice = { scenarioId: string; personaId?: string };

export function category(entry: CatalogEntry) {
    return entry.kind === "persona" ? entry.item.focus : entry.item.industry;
}

// Show different motivations and industries side by side before repeating a group.
export function mixGroups<T>(items: T[], key: (item: T) => string) {
    const rows: T[][] = [];
    const positions = new Map<string, number>();
    for (const item of items) {
        const group = key(item);
        const row = positions.get(group) ?? 0;
        (rows[row] ??= []).push(item);
        positions.set(group, row + 1);
    }
    return rows.flat();
}

export function browseLibrary(data: BuyerLibrary | undefined, byScenario: boolean, query: string, group: string) {
    const scenarios = data?.scenarios ?? [];
    const personas = data?.personas ?? [];
    const groups = [...new Set(byScenario ? scenarios.map(item => item.industry) : personas.map(item => item.focus))]
        .sort((a, b) => a.localeCompare(b, "ru"));
    const entries: CatalogEntry[] = [];
    if (byScenario) {
        const owners = new Map<string, BuyerPersona>();
        for (const person of personas) {
            for (const id of person.scenarioIds) owners.set(id, person);
        }
        for (const item of scenarios) {
            if (matchesScenario(item, query, group)) entries.push({ kind: "scenario", item, owner: owners.get(item.id) });
        }
    } else {
        const byId = new Map(scenarios.map(item => [item.id, item]));
        for (const item of personas) {
            const example = findPersonaExample(item, query, group);
            if (example >= 0) {
                entries.push({ kind: "persona", item, example, cases: item.scenarioIds.flatMap(id => byId.get(id) ?? []) });
            }
        }
    }
    return { entries: mixGroups(entries, category), groups, total: byScenario ? scenarios.length : personas.length };
}
