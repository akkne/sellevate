"use client";

import { useNotificationCopy } from "@/features/notifications/hooks/use-notification-copy";
import { notificationHref } from "@/features/notifications/notification-href";
import { Icon } from "@/shared/components/icon";
import type { NotificationData } from "@/features/notifications/hooks/use-notifications";
import { formatRelativeTimestamp, getNotificationVisualMeta } from "@/features/notifications/constants/notification-meta";

interface NotificationCardProps {
    notification: NotificationData;
    onRead: (notification: NotificationData) => void;
    onNavigate: () => void;
}

export function NotificationCard({ notification, onRead, onNavigate }: NotificationCardProps) {
    const t = useNotificationCopy();
    const visualMeta = getNotificationVisualMeta(notification.notificationType);
    const isUnread = !notification.isRead;

    const isChat = notification.notificationType === "ChatMessageReceived";
    const title = isChat ? t.message : notification.notificationType === "AssignmentIssued" ? t.homework : notification.title;

    const href = notificationHref(notification);
    const rowClass = `flex w-full cursor-pointer items-start gap-3 border-b border-line px-4 py-3 text-left transition-colors focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-ink ${isUnread ? "bg-indigo-soft/40 hover:bg-indigo-soft/60" : "bg-surface hover:bg-bg-2"}`;
    const content = (
        <>
            <span
                className={`flex-shrink-0 w-9 h-9 rounded-full bg-bg-2 flex items-center justify-center ${visualMeta.iconColorClassName}`}
            >
                <Icon name={visualMeta.iconName} size="md" />
            </span>
            <span className="flex-1 min-w-0">
                <span className="flex items-center justify-between gap-2">
                    <span className={`text-sm ${isUnread ? "font-semibold text-ink" : "text-ink-3"}`}>
                        {title}
                    </span>
                    <span className="text-[11px] text-ink-3 whitespace-nowrap">
                        {formatRelativeTimestamp(notification.createdAt, t.locale, t.justNow)}
                    </span>
                </span>
                <span className="mt-0.5 line-clamp-2 text-xs text-ink-3">
                    {isChat && notification.body ? t.from(notification.body) : notification.body}
                </span>
            </span>
            {isUnread && (
                <span
                    aria-hidden
                    className="flex-shrink-0 mt-1.5 w-2 h-2 rounded-full bg-ink"
                />
            )}
        </>
    );

    if (href) {
        return (
            <a href={href} className={rowClass} onClick={event => {
                onRead(notification);
                if (!event.metaKey && !event.ctrlKey && !event.shiftKey && !event.altKey) onNavigate();
            }} onAuxClick={event => { if (event.button === 1) onRead(notification); }}>
                {content}
            </a>
        );
    }

    return (
        <details onToggle={event => { if (event.currentTarget.open) onRead(notification); }}>
            <summary className={rowClass}>{content}</summary>
            <p className="whitespace-pre-wrap px-4 py-3 text-sm text-ink">{notification.body}</p>
        </details>
    );
}
