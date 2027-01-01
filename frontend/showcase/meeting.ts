import type { Activity, Assignment, Attempt, Workspace } from "./domain";
import { companies } from "./data/organizations";
import { createWorkspace } from "./history";
import { canVisit, isSection, type Route } from "./session";

const key = "sellevate:showcase:2";
export const idleLimit = 30 * 60_000;
export const warningTime = 2 * 60_000;

// Save only changes to this tab. The three months of synthetic history are rebuilt
// from the session's start date. No binary audio or credentials are kept here.
export interface Location {
    person: string;
    route: Omit<Route, "review">;
    reviewed?: { at: number; memberId: string };
}

interface Changes {
    attempts: Attempt[];
    assignments: Assignment[];
}

interface Snapshot {
    started: number;
    last: number;
    position?: Location;
    work: Record<string, Changes>;
    drafts: Record<string, unknown>;
    dark: boolean;
}

export function position(person: string, page: Route): Location {
    const { review, ...route } = page;
    return { person, route, reviewed: review && { at: review.at, memberId: review.memberId } };
}

function valid(activity: Activity) {
    const limit = { call: 4, lesson: 20, exam: 5 }[activity.kind];
    return Number.isInteger(activity.index) && activity.index >= 0 && activity.index < limit;
}

export function locate(workspaces: Workspace[], location?: Location) {
    if (!location) return;
    const industry = workspaces.findIndex(ws => ws.people.some(p => p.id === location.person));
    const workspace = workspaces[industry];
    if (!workspace) return;
    const actor = workspace.people.find(p => p.id === location.person)!;
    const route: Route = { ...location.route };
    if (!isSection(route.page) || !canVisit(actor.role, route) || (route.activity && !valid(route.activity))) return;
    if (route.member && !workspace.people.some(p => p.id === route.member)) return;
    if (location.reviewed) {
        const { at, memberId } = location.reviewed;
        route.review = workspace.attempts.find(a => a.memberId === memberId && a.at === at && a.dialog &&
            (!a.live || actor.role !== "rep" || a.memberId === actor.id));
    }
    return { industry, actor, route };
}

export class Meeting {
    private committed = 0;
    private active = true;
    readonly data: Snapshot;
    readonly workspaces: Workspace[];
    readonly initial;

    constructor(now: number, stored?: Snapshot) {
        this.data = stored ?? { started: now, last: now, work: {}, drafts: {}, dark: false };
        this.workspaces = companies.map(company => {
            const ws = createWorkspace(company, this.data.started);
            const incoming = this.data.work[company.id];
            if (incoming) {
                const known = (id: string) => ws.people.some(p => p.id === id);
                ws.attempts.unshift(...incoming.attempts.filter(a =>
                    a.live && known(a.memberId) && valid(a) && a.at >= this.data.started && a.at <= now));
                ws.assignments.unshift(...incoming.assignments.filter(a =>
                    valid(a) && known(a.author) && a.members.every(known) && a.created <= now));
            }
            return ws;
        });
        this.initial = locate(this.workspaces, this.data.position);
    }

    static resume(now: number) {
        try {
            const text = sessionStorage.getItem(key);
            if (text) {
                const snapshot: Snapshot = JSON.parse(text);
                if (Number.isFinite(snapshot.started) && snapshot.started <= snapshot.last && snapshot.last <= now &&
                    now - snapshot.last < idleLimit && snapshot.drafts && snapshot.work) return new Meeting(now, snapshot);
                sessionStorage.removeItem(key);
            }
        } catch { /* Restricted browser or an obsolete snapshot. Continue in memory. */ }
        return new Meeting(now);
    }

    enter(person: string, route: Route, workspaces: Workspace[]) {
        this.data.position = position(person, route);
        for (const ws of workspaces) {
            this.data.work[ws.company.id] = {
                attempts: ws.attempts.filter(a => a.live),
                assignments: ws.assignments.filter(a => a.id.startsWith("task-")),
            };
        }
        this.save();
    }

    touch(now: number) {
        this.data.last = now;
        // Don't block chart scrubbing on synchronous browser storage.
        if (now - this.committed >= 10_000) this.save();
    }

    theme(dark: boolean) {
        this.data.dark = dark;
        this.save();
    }

    store(key: string, value?: unknown) {
        if (value === undefined) delete this.data.drafts[key];
        else this.data.drafts[key] = value;
        this.save();
    }

    save() {
        if (!this.active) return;
        this.committed = this.data.last;
        try {
            sessionStorage.setItem(key, JSON.stringify(this.data));
        } catch {
            // If storage is full, never revive an older session on reload.
            try { sessionStorage.removeItem(key); } catch { /* Memory-only tab. */ }
        }
    }

    clear() {
        this.active = false;
        try { sessionStorage.removeItem(key); } catch { /* Memory-only tab. */ }
    }
}
