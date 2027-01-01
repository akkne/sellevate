import { createContext, useContext, useLayoutEffect, useState } from "react";
import type { Meeting } from "./meeting";
import type { Activity, Assignment, Attempt, Company, Person, Role, Workspace } from "./domain";

const sections = ["overview", "team", "tasks", "course", "practice", "library", "reviews", "personal"] as const;
export type Section = typeof sections[number];

export function isSection(value: string): value is Section {
    return sections.some(page => value === page);
}

export interface Route {
    page: Section;
    member?: string;
    activity?: Activity;
    block?: number;
    review?: Attempt;
    report?: boolean;
    examResults?: boolean;
    voice?: boolean;
    material?: string;
    category?: number;
}

export interface Session {
    meeting: Meeting;
    workspace: Workspace;
    actor: Person;
    route: Route;
    now: number;
    go: (route: Route) => void;
    as: (person: Person, route?: Route) => void;
    switchCompany: (company: Company) => void;
    record: (attempt: Omit<Attempt, "memberId" | "at" | "live">) => Attempt;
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

export function defaultActor(workspace: Workspace, role: Role) {
    return workspace.people[role === "director" ? 0 : role === "coach" ? 1 : 3];
}

// A presenter can bookmark a starting screen. A link never sends a request to
// a provider, opens the microphone, starts a test or resets existing progress.
export function launchScreen(workspaces: Workspace[], search: string) {
    const params = new URLSearchParams(search);
    const industry = workspaces.findIndex(ws => ws.company.id === params.get("company"));
    const role = params.get("role") ?? "director";
    if (industry < 0 || (role !== "director" && role !== "coach" && role !== "rep")) return;
    const actor = defaultActor(workspaces[industry], role);
    const page = params.get("page") ?? startPage(role);
    if (!isSection(page)) return;
    const route: Route = { page };
    if (canVisit(role, route)) return { industry, actor, route };
}

export function destination(activity: Activity): Route {
    return { page: activity.kind === "call" ? "practice" : "course", activity };
}

export function canVisit(role: Role, route: Route) {
    if (route.page === "overview" || route.report) return role === "director";
    if (route.page === "team" || route.member || route.examResults) return role !== "rep";
    return true;
}

// Drafts are scoped by company, employee and exercise. Leaving an unfinished
// lesson or switching to the material it refers to must not lose the answer.
export function useCheckpoint<T>(name: string, initial: T, persist = true) {
    const { meeting, actor } = useSession();
    const key = `${actor.id}/${name}`;
    const [value, set] = useState<T>(() => (meeting.data.drafts[key] as T | undefined) ?? initial);
    useLayoutEffect(() => {
        meeting.store(key, persist ? value : undefined);
    }, [key, meeting, value, persist]);
    function forget() {
        meeting.store(key);
    }
    return [value, set, forget] as const;
}
