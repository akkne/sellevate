import type { NotificationData } from "./hooks/use-notifications";

type NotificationTarget = Pick<NotificationData, "notificationType" | "actionUrl" | "relatedEntityId" | "body">;

function localAction(value: string | null): URL | null {
    if (!value?.startsWith("/") || value.startsWith("//") || value.includes("\\")) return null;
    const base = "https://sellevate.invalid";
    try {
        const url = new URL(value, base);
        return url.origin === base && !url.pathname.startsWith("//") ? url : null;
    } catch {
        return null;
    }
}

function withParam(path: string, key: string, value: string | null | undefined): string {
    return value ? `${path}?${new URLSearchParams({ [key]: value })}` : path;
}

export function notificationHref({ notificationType, actionUrl, relatedEntityId, body }: NotificationTarget): string | null {
    const url = localAction(actionUrl);
    const action = url && `${url.pathname}${url.search}${url.hash}`;
    const entityId = relatedEntityId?.split(":")[0];

    switch (notificationType) {
        case "ChatMessageReceived": {
            const chat = relatedEntityId || url?.searchParams.get("conversation") || url?.searchParams.get("conv")
                || url?.pathname.match(/^\/friends\/chat\/([^/]+)$/)?.[1];
            return chat ? withParam("/inbox/messages", "conversation", chat) : withParam("/inbox/messages", "sender", body);
        }
        case "FriendRequestReceived":
            return withParam("/inbox/requests", "request", relatedEntityId);
        case "FriendRequestAccepted": {
            const contact = relatedEntityId || url?.pathname.match(/^\/friends\/([^/]+)$/)?.[1];
            return contact ? withParam("/inbox/requests", "contact", contact) : "/inbox/requests?accepted";
        }
        case "AssignmentIssued":
        case "AssignmentDeadlineApproaching":
        case "AssignmentReminder":
            return withParam("/team/homework", "assignment", entityId || url?.searchParams.get("assignment"));
        case "DiscussReplyReceived":
            if (!url || !/^\/discuss\/[^/]+$/.test(url.pathname)) return "/discuss";
            if (relatedEntityId) url.hash = `reply-${relatedEntityId}`;
            return `${url.pathname}${url.search}${url.hash}`;
        case "UserWelcome":
            return "/tree";
        case "CompanyFollowUpDue":
            return action || (entityId ? `/companies/${encodeURIComponent(entityId)}` : "/companies");
        case "DialogReviewCommented":
        case "DialogReviewResolved":
            return withParam("/dialog-reviews", "note", relatedEntityId || url?.searchParams.get("note"));
        case "DialogReviewDisputed":
            return action || withParam("/org/reviews", "note", relatedEntityId);
        case "AssignmentDeadlineDigest":
            return action || (entityId ? `/org/assignments/${encodeURIComponent(entityId)}?action=remind&scope=not_started` : "/org/assignments");
        default:
            return action;
    }
}
