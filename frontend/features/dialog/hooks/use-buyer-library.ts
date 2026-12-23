import { useQuery } from "@tanstack/react-query";
import { apiClient } from "@/shared/api/api-client";
import type { BuyerLibrary, BuyerPersona, BuyerScenario } from "./use-dialog";

export function useBuyerLibrary() {
    return useQuery({
        queryKey: ["dialog", "buyer-scenarios"],
        queryFn: () => apiClient.get<BuyerLibrary>("/dialog/buyer-scenarios"),
        retry: false,
    });
}

function matchesBuyerSearch(search: string, parts: string[]) {
    if (!search.trim()) return true;
    const normalize = (text: string) => text.toLocaleLowerCase("ru-RU").replaceAll("ё", "е");
    const text = normalize(parts.join(" "));
    return normalize(search.trim()).split(/\s+/).every(word => text.includes(word));
}

export function matchesScenario(item: BuyerScenario, search: string, industry: string) {
    return (!industry || item.industry === industry)
        && matchesBuyerSearch(search, [item.title, item.industry, item.brief, item.goal]);
}

/** If a quote triggered the match, open that example so the result explains itself. */
export function findPersonaExample(item: BuyerPersona, search: string, focus: string) {
    if (focus && item.focus !== focus) return -1;
    if (!search.trim()) return 0;
    const profile = [item.title, item.focus, item.description];
    const hit = item.examples.findIndex(example => matchesBuyerSearch(search, [...profile, example]));
    if (hit !== -1) return hit;
    return matchesBuyerSearch(search, [...profile, ...item.examples]) ? 0 : -1;
}
