import { createContext, useContext } from "react";
import type { Activity, Assignment, Attempt, Company, Person, Role, Workspace } from "./domain";

export type Section = "overview" | "team" | "tasks" | "course" | "practice" | "library" | "reviews" | "personal";

export interface Route {
    page: Section;
    member?: string;
    activity?: Activity;
    block?: number;
    review?: Attempt;
    report?: boolean;
    voice?: boolean;
}

export interface Session {
    workspace: Workspace;
    actor: Person;
    route: Route;
    now: number;
    go: (route: Route) => void;
    as: (person: Person, route?: Route) => void;
    switchCompany: (company: Company) => void;
    record: (attempt: Omit<Attempt, "memberId" | "at" | "live">) => void;
    assign: (task: Omit<Assignment, "id" | "created" | "author">) => void;
    setupTask: (activity?: Activity, person?: Person) => void;
}

export const SessionContext = createContext<Session | null>(null);
export function useSession() {
    const value = useContext(SessionContext);
    if (!value) throw new Error("Сеанс демонстрации недоступен.");
    return value;
}

export function startPage(role: Role): Section {
    return role === "director" ? "overview" : role === "coach" ? "course" : "personal";
}

export function destination(activity: Activity): Route {
    return { page: activity.kind === "call" ? "practice" : "course", activity };
}

export function canVisit(role: Role, route: Route) {
    if (route.page === "overview" || route.report) return role === "director";
    if (route.page === "team" || route.member) return role !== "rep";
    return true;
}
