import { useCallback, useEffect, useLayoutEffect, useRef, useState } from "react";
import { Modal } from "@/shared/components/modal";
import { Meeting, locate, position } from "./meeting";
import { useIdleReset } from "./idle";
import { type Activity, type Assignment, type Attempt, type Company, type Person } from "./domain";
import { SessionContext, canVisit, defaultActor, launchScreen, startPage, type Route, type Session } from "./session";
import { Navigation } from "./components/navigation";
import { Tour, stops } from "./components/tour";
import { Dashboard } from "./components/dashboard";
import { People, Profile } from "./components/people";
import { Assignments, IssueTask } from "./components/assignments";
import { Library } from "./components/library";
import { Course } from "./components/course";
import { Practice, Reviews } from "./components/practice";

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

function DemoSession({ reset: restart }: { reset: () => void }) {
    const [now, setNow] = useState(() => Date.now());
    const [meeting] = useState(() => Meeting.resume(now));
    const [workspaces, update] = useState(meeting.workspaces);
    const [initial] = useState(() => launchScreen(workspaces, location.search) ?? meeting.initial);
    const [industry, choose] = useState(initial?.industry ?? 0);
    const workspace = workspaces[industry];
    const [visit, setVisit] = useState<Visit>(() => initial ?? { actor: workspace.people[0], route: { page: "overview" } });
    const { actor, route } = visit;
    const reset = useCallback(() => {
        meeting.clear();
        restart();
    }, [meeting, restart]);
    const [preset, setPreset] = useState<TaskPreset | null>(null);
    const [tour, setTour] = useState<{ index: number; original: Visit } | null>(null);
    const { warn, stay } = useIdleReset(meeting, reset);
    const main = useRef<HTMLElement>(null);

    useLayoutEffect(() => {
        const current = tour?.original ?? visit;
        meeting.enter(current.actor.id, current.route, workspaces);
        if (!tour) {
            history.replaceState({ started: meeting.data.started, location: position(actor.id, route) }, "", location.pathname);
        }
    }, [meeting, workspaces, visit, actor, route, tour]);

    useEffect(() => {
        function back(event: PopStateEvent) {
            const restored = event.state?.started === meeting.data.started && locate(workspaces, event.state.location);
            setTour(null);
            setPreset(null);
            if (restored) {
                choose(restored.industry);
                setVisit(restored);
            }
        }
        window.addEventListener("popstate", back);
        return () => window.removeEventListener("popstate", back);
    }, [meeting, workspaces]);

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
        history.pushState({ started: meeting.data.started, location: position(person.id, target) }, "");
        setVisit({ actor: person, route: target });
    }

    function switchCompany(company: Company) {
        const selected = workspaces.findIndex(w => w.company === company);
        if (selected < 0 || selected === industry) return;
        const person = defaultActor(workspaces[selected], actor.role);
        history.pushState({ started: meeting.data.started, location: position(person.id, { page: startPage(person.role) }) }, "");
        choose(selected);
        setTour(null);
        setVisit({ actor: person, route: { page: startPage(person.role) } });
    }

    const record: Session["record"] = result => {
        const at = Date.now();
        const attempt: Attempt = { ...result, at, memberId: actor.id, live: true };
        setNow(at);
        update(all => all.map(w => w.company === workspace.company ? { ...w, attempts: [attempt, ...w.attempts] } : w));
        return attempt;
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
        meeting, actor, route, now, workspace, record, assign, as, switchCompany, go: target => as(actor, target),
        setupTask: (activity, person) => {
            if (actor.role !== "rep" && (!person || (person.role === "rep" && workspace.people.includes(person)))) {
                setTour(null);
                setPreset({ activity, person });
            }
        },
    };

    return <SessionContext.Provider value={session}>
        <div className="screen-scale showcase-frame relative min-h-(--screen-height) text-ink" data-brand={workspace.company.id}>
            <Navigation reset={reset} startTour={tour ? closeTour : () => jump(0)} touring={!!tour} />
            <main tabIndex={-1} ref={main} className="demo-main min-w-0 print:ml-0">
                <div className="demo-content mx-auto min-w-0 space-y-4 print:max-w-none print:p-0">
                    {tour && <Tour index={tour.index} close={closeTour} jump={jump}
                        tryIt={() => as(actor, { page: "practice", activity: { kind: "call", index: 0 } })}/>}
                    <Screen key={`${actor.id}-${route.page}-${route.activity?.kind}-${route.activity?.index}-${route.member}`} route={route} />
                    <footer className="demo-footer print:hidden">Демонстрация Sellevate. Все компании, имена и показатели вымышлены.</footer>
                </div>
            </main>
        </div>
        {preset && <IssueTask {...preset} close={() => setPreset(null)}/>}
        {warn && <Modal open onClose={stay} title="Демо скоро начнётся заново" size="sm"
            footer={<button className="demo-primary" onClick={stay}>Продолжить встречу</button>}>
            После 30 минут бездействия удалятся ответы и задания этой встречи. До сброса осталось не больше двух минут.
        </Modal>}
    </SessionContext.Provider>;
}

export function Showcase() {
    const [session, next] = useState(0);
    const reset = useCallback(() => next(n => n + 1), []);
    return <DemoSession key={session} reset={reset}/>;
}
