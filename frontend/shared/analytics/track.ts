import { apiClient } from "@/shared/api/api-client";
import { TimingConstants } from "@/shared/constants/timing-constants";

/**
 * The Analytics module accepts only the names in `Features/Tracking/Constants/TrackedEvents.cs`.
 * A short timeout limits connection use on page load. Anonymous visits and failed requests
 * are skipped without interrupting the page.
 */

export type TrackedPage =
    | "tree"
    | "dialog"
    | "profile"
    | "guidebook"
    | "friends"
    | "discuss"
    | "session"
    | "login"
    | "register"
    | "invite"
    | "onboarding"
    | "admin"
    | "other";

export type TrackedEvent =
    | "start_dialog"
    | "start_lesson"
    | "complete_lesson"
    | "open_skill"
    | "open_technique"
    | "send_message"
    | "add_friend"
    | "edit_profile";

const PAGE_VIEW_EVENT = "page_view";

function hasAccessToken(): boolean {
    return (
        typeof window !== "undefined" &&
        localStorage.getItem("accessToken") !== null
    );
}

async function send(event: string, page: TrackedPage): Promise<void> {
    if (!hasAccessToken()) return;
    try {
        await apiClient.post(
            "/tracking/events",
            { event, page },
            { timeoutMs: TimingConstants.fiveSecondsMs }
        );
    } catch {
        // best-effort: analytics must never surface errors to the user
    }
}

export function trackEvent(event: TrackedEvent, page: TrackedPage): void {
    void send(event, page);
}

export function trackPageView(page: TrackedPage): void {
    void send(PAGE_VIEW_EVENT, page);
}
