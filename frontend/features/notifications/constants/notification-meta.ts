import type { NotificationTypeKey } from "@/features/notifications/hooks/use-notifications";
import type { IconName } from "@/shared/components/icon";

export interface NotificationVisualMeta {
    iconName: IconName;
    iconColorClassName: string;
}

const DEFAULT_VISUAL_META: NotificationVisualMeta = {
    iconName: "bell",
    iconColorClassName: "text-ink-3",
};

const VISUAL_META_BY_TYPE: Partial<Record<NotificationTypeKey, NotificationVisualMeta>> = {
    FriendRequestReceived: {
        iconName: "user",
        iconColorClassName: "text-indigo",
    },
    FriendRequestAccepted: {
        iconName: "users",
        iconColorClassName: "text-indigo",
    },
    AssignmentIssued: {
        iconName: "book",
        iconColorClassName: "text-ink-2",
    },
    ChatMessageReceived: {
        iconName: "message",
        iconColorClassName: "text-ink-2",
    },
};

export function getNotificationVisualMeta(notificationType: string): NotificationVisualMeta {
    return VISUAL_META_BY_TYPE[notificationType as NotificationTypeKey] ?? DEFAULT_VISUAL_META;
}

export function formatRelativeTimestamp(isoTimestamp: string, locale: string, justNow: string, nowDate: Date = new Date()): string {
    const createdAtDate = new Date(isoTimestamp);
    const differenceMilliseconds = nowDate.getTime() - createdAtDate.getTime();
    const differenceMinutes = Math.floor(differenceMilliseconds / 60000);

    if (differenceMinutes < 1) return justNow;
    const formatter = new Intl.RelativeTimeFormat(locale, { style: "short" });
    if (differenceMinutes < 60) return formatter.format(-differenceMinutes, "minute");

    const differenceHours = Math.floor(differenceMinutes / 60);
    if (differenceHours < 24) return formatter.format(-differenceHours, "hour");

    const differenceDays = Math.floor(differenceHours / 24);
    if (differenceDays < 7) return formatter.format(-differenceDays, "day");

    return createdAtDate.toLocaleDateString(locale, { day: "numeric", month: "short" });
}
