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
    onDelete: () => void;
    deleting: boolean;
    markingRead: boolean;
}

export function NotificationCard({ notification, onRead, onNavigate, onDelete, deleting, markingRead }: NotificationCardProps) {
    const t = useNotificationCopy();
    const visualMeta = getNotificationVisualMeta(notification.notificationType);
    const isUnread = !notification.isRead;

    const isChat = notification.notificationType === "ChatMessageReceived";
    const title = isChat ? t.message : notification.notificationType === "AssignmentIssued" ? t.homework : notification.title;

    const href = notificationHref(notification);
    const rowClass = "flex w-full cursor-pointer items-start gap-2 px-3 py-3 text-left hover:bg-bg-2 focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-ink";
    const actionClass = "inline-flex size-9 shrink-0 items-center justify-center rounded-md text-ink-3 hover:bg-bg-2 focus-visible:outline-2 focus-visible:outline-ink disabled:opacity-50";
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

    return (
        <div className={`flex items-start border-b border-line ${isUnread ? "bg-indigo-soft/40" : "bg-surface"}`}>
            <div className="min-w-0 flex-1">
                {href ? (
                    <a href={href} className={rowClass} onClick={event => {
                        onRead(notification);
                        if (!event.metaKey && !event.ctrlKey && !event.shiftKey && !event.altKey) onNavigate();
                    }} onAuxClick={event => { if (event.button === 1) onRead(notification); }}>
                        {content}
                    </a>
                ) : (
                    <details onToggle={event => { if (event.currentTarget.open) onRead(notification); }}>
                        <summary className={rowClass}>{content}</summary>
                        <p className="whitespace-pre-wrap px-4 py-3 text-sm text-ink">{notification.body}</p>
                    </details>
                )}
            </div>
            <div className="flex items-center py-2 pr-1">
                {isUnread && (
                    <button type="button" className={actionClass} title={t.markRead}
                        aria-label={`${t.markRead} — ${title}`} disabled={markingRead || deleting}
                        onClick={() => onRead(notification)}>
                        <Icon name="check" size="sm" />
                    </button>
                )}
                <button type="button" className={actionClass} title={t.remove}
                    aria-label={`${t.remove} — ${title}`} disabled={deleting} onClick={onDelete}>
                    <Icon name="delete" size="sm" />
                </button>
            </div>
        </div>
    );
}
