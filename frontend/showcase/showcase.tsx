import { useCallback, useEffect, useRef, useState } from "react";
import { Modal } from "@/shared/components/modal";
import { companies } from "./data/organizations";
import { createWorkspace } from "./history";
import { type Activity, type Assignment, type Attempt, type Company, type Person } from "./domain";
import { SessionContext, canVisit, startPage, type Route, type Session } from "./session";
import { Navigation } from "./components/navigation";
import { Tour, stops } from "./components/tour";
import { Dashboard } from "./components/dashboard";
import { People, Profile } from "./components/people";
import { Assignments, IssueTask } from "./components/assignments";
import { Library } from "./components/library";
import { Course } from "./components/course";
import { Practice, Reviews } from "./components/practice";

export const idleLimit = 30 * 60_000;

function useIdleReset(reset: () => void) {
    const [warn, setWarn] = useState(false);
    const last = useRef(0);
    useEffect(() => {
        if (!last.current) last.current = Date.now();
        function check(event?: Event) {
            const idle = Date.now() - last.current;
            if (idle >= idleLimit || (event instanceof PageTransitionEvent && event.persisted)) {
                event?.stopImmediatePropagation();
                reset();
            } else if (!warn && event && ["pointerdown", "keydown", "input", "wheel"].includes(event.type)) {
                last.current = Date.now();
            } else if (idle >= idleLimit - 60_000) setWarn(true);
        }
        const events = ["pointerdown", "keydown", "input", "wheel", "pageshow", "focus", "visibilitychange"];
        for (const name of events) window.addEventListener(name, check, true);
        const timer = window.setInterval(check, 5_000);
        return () => {
            window.clearInterval(timer);
            for (const name of events) window.removeEventListener(name, check, true);
        };
    }, [reset, warn]);
    return { warn, stay: () => { last.current = Date.now(); setWarn(false); } };
}

function Screen({ route }: { route: Route }) {
    switch (route.page) {
        case "overview": return <Dashboard/>;
        case "personal": return <Profile/>;
        case "tasks": return <Assignments/>;
        case "team": return route.member ? <Profile/> : <People/>;
        case "practice": return <Practice/>;
        case "reviews": return <Reviews/>;
        case "course": return <Course/>;
        case "library": return <Library/>;
    }
}

type TaskPreset = { activity?: Activity; person?: Person };
type Visit = { actor: Person; route: Route };

function DemoSession({ reset }: { reset: () => void }) {
    const [now, setNow] = useState(() => Date.now());
    const [workspaces, update] = useState(() => companies.map(company => createWorkspace(company, now)));
    const [industry, choose] = useState(0);
    const workspace = workspaces[industry];
    const [visit, setVisit] = useState<Visit>(() => ({ actor: workspace.people[0], route: { page: "overview" } }));
    const { actor, route } = visit;
    const [preset, setPreset] = useState<TaskPreset | null>(null);
    const [tour, setTour] = useState<{ index: number; original: Visit } | null>(null);
    const { warn, stay } = useIdleReset(reset);
    const main = useRef<HTMLElement>(null);

    useEffect(() => {
        window.scrollTo({ top: 0, left: 0, behavior: "instant" });
        main.current?.focus({ preventScroll: true });
    }, [visit]);

    function closeTour() {
        if (tour) setVisit(tour.original);
        setTour(null);
    }
    useEffect(() => {
        if (!tour) return;
        function escape(event: KeyboardEvent) {
            if (event.key === "Escape" && tour) {
                setVisit(tour.original);
                setTour(null);
            }
        }
        window.addEventListener("keydown", escape);
        return () => window.removeEventListener("keydown", escape);
    }, [tour]);

    function jump(index: number) {
        const stop = stops[index];
        setTour({ index, original: tour?.original ?? visit });
        setVisit({ actor: workspace.people[stop.member], route: stop.route });
    }

    function as(person: Person, target: Route = { page: startPage(person.role) }) {
        if (!workspace.people.includes(person) || !canVisit(person.role, target)) return;
        setTour(null);
        setVisit({ actor: person, route: target });
    }

    function switchCompany(company: Company) {
        const selected = workspaces.findIndex(w => w.company === company);
        if (selected < 0 || selected === industry) return;
        const person = workspaces[selected].people[actor.role === "director" ? 0 : actor.role === "coach" ? 1 : 3];
        choose(selected);
        setTour(null);
        setVisit({ actor: person, route: { page: startPage(person.role) } });
    }

    const record: Session["record"] = result => {
        const at = Date.now();
        const attempt: Attempt = { ...result, at, memberId: actor.id, live: true };
        setNow(at);
        update(all => all.map(w => w.company === workspace.company ? { ...w, attempts: [attempt, ...w.attempts] } : w));
    };

    const assign: Session["assign"] = task => {
        if (actor.role === "rep" || !task.members.length ||
            !task.members.every(id => workspace.people.some(p => p.id === id && p.role === "rep"))) return;
        const created = Date.now();
        const assignment: Assignment = { ...task, created, author: actor.id, id: `task-${created}` };
        setNow(created);
        update(all => all.map(w => w.company === workspace.company ? { ...w, assignments: [assignment, ...w.assignments] } : w));
        setPreset(null);
        as(actor, { page: "tasks" });
    };

    const session: Session = {
        actor, route, now, workspace, record, assign, as, switchCompany, go: target => as(actor, target),
        setupTask: (activity, person) => {
            if (actor.role !== "rep") {
                setTour(null);
                setPreset({ activity, person });
            }
        },
    };

    return <SessionContext.Provider value={session}>
        <div className="screen-scale relative min-h-(--screen-height) text-ink" data-brand={workspace.company.id}>
            <Navigation reset={reset} startTour={tour ? closeTour : () => jump(0)} touring={!!tour} />
            <main tabIndex={-1} ref={main} className="min-w-0 lg:ml-54 print:ml-0">
                <div className="mx-auto max-w-[76rem] space-y-5 px-3.5 pt-5 pb-26 sm:px-6 sm:pt-6 lg:pb-10 xl:px-8 print:max-w-none print:p-0">
                    {tour && <Tour index={tour.index} close={closeTour} jump={jump}
                        tryIt={() => as(actor, { page: "practice", activity: { kind: "call", index: 0 } })}/>}
                    <Screen key={`${actor.id}-${route.page}-${route.activity?.kind}-${route.activity?.index}-${route.member}`} route={route} />
                </div>
            </main>
        </div>
        {preset && <IssueTask {...preset} close={() => setPreset(null)}/>}
        {warn && <Modal open onClose={stay} title="Демо скоро начнётся заново" size="sm"
            footer={<button className="demo-primary" onClick={stay}>Продолжить встречу</button>}>
            После 30 минут бездействия удалятся ответы и задания этой встречи. До сброса осталось меньше минуты.
        </Modal>}
    </SessionContext.Provider>;
}

export function Showcase() {
    const [session, next] = useState(0);
    const reset = useCallback(() => next(n => n + 1), []);
    useEffect(() => { window.speechSynthesis?.getVoices(); }, []);
    return <DemoSession key={session} reset={reset}/>;
}
