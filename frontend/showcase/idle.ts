import { useEffect, useState } from "react";
import { idleLimit, warningTime, type Meeting } from "./meeting";

export function useIdleReset(meeting: Meeting, reset: () => void) {
    const [warn, setWarn] = useState(false);
    useEffect(() => {
        // A dialog restores focus and can scroll the page on its own. Only user input
        // (including the wheel, keyboard and touch) extends the meeting.
        const inputEvents = ["pointermove", "pointerdown", "keydown", "input", "wheel", "touchmove"];
        function check(event?: Event) {
            const now = Date.now();
            const idle = now - meeting.data.last;
            if (idle >= idleLimit) {
                event?.stopImmediatePropagation();
                reset();
            } else if (event && !warn && inputEvents.includes(event.type)) {
                if (event.type !== "pointermove" || (event as PointerEvent).movementX || (event as PointerEvent).movementY) {
                    meeting.touch(now);
                }
            } else if (idle >= idleLimit - warningTime) setWarn(true);
        }
        const flush = () => meeting.save();
        const events = [...inputEvents, "pageshow", "focus", "visibilitychange"];
        for (const name of events) window.addEventListener(name, check, { capture: true, passive: true });
        window.addEventListener("pagehide", flush);
        const timer = window.setInterval(check, 5_000);
        check();
        return () => {
            window.clearInterval(timer);
            for (const name of events) window.removeEventListener(name, check, true);
            window.removeEventListener("pagehide", flush);
        };
    }, [meeting, reset, warn]);
    return { warn, stay: () => { meeting.touch(Date.now()); meeting.save(); setWarn(false); } };
}
