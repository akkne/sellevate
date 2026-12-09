"use client";

import { useNotificationCopy } from "@/features/notifications/hooks/use-notification-copy";
import {
    useDeleteNotification,
    useMarkAllNotificationsAsRead,
    useMarkNotificationAsRead,
    useNotifications,
    type NotificationData,
} from "@/features/notifications/hooks/use-notifications";
import { NotificationCard } from "./notification-card";

interface NotificationPanelProps {
    isOpen: boolean;
    unreadCount: number;
    onRequestClose: () => void;
}

export function NotificationPanel({ isOpen, unreadCount, onRequestClose }: NotificationPanelProps) {
    const t = useNotificationCopy();
    const { data: notifications, isLoading, isError } = useNotifications(isOpen);
    const deleteMutation = useDeleteNotification();
    const markAsReadMutation = useMarkNotificationAsRead();
    const markAllAsReadMutation = useMarkAllNotificationsAsRead();

    if (!isOpen) return null;

    const hasUnread = unreadCount > 0 || (notifications ?? []).some((notification) => !notification.isRead);

    function handleReadNotification(notification: NotificationData) {
        if (!notification.isRead) {
            markAsReadMutation.mutate(notification.id);
        }
    }

    function handleMarkAllAsRead() {
        markAllAsReadMutation.mutate();
    }

    return (
        <>
            <div
                aria-hidden
                className="fixed inset-0 z-40 bg-black/30 in-[.rail]:hidden"
                onClick={onRequestClose}
            />
            {/* `top` must include the safe-area inset: the mobile topbar is
                56px + env(safe-area-inset-top) tall, so a flat top-14 laid the panel over
                the topbar's own buttons — including the bell that closes it. */}
            <div
                role="dialog"
                aria-label={t.title}
                className="fixed inset-x-0 top-[calc(56px+env(safe-area-inset-top))] z-50 flex max-h-[calc(100dvh-150px)] flex-col overflow-hidden rounded-[var(--r-md)] border border-line bg-surface shadow-lg in-[.rail]:absolute in-[.rail]:inset-x-auto in-[.rail]:top-auto in-[.rail]:bottom-0 in-[.rail]:left-full in-[.rail]:ml-3 in-[.rail]:max-h-[80dvh] in-[.rail]:w-96 in-[.rail]:rounded-[var(--r-lg)]"
            >
                <header className="flex items-center justify-between gap-2 px-4 py-2 border-b border-line bg-bg-2">
                    <h2 className="text-sm font-semibold text-ink">{t.title}</h2>
                    <button
                        type="button"
                        onClick={handleMarkAllAsRead}
                        disabled={!hasUnread || markAllAsReadMutation.isPending}
                        className="min-h-9 rounded-md px-2 text-sm font-semibold text-ink enabled:hover:bg-surface enabled:hover:underline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ink disabled:text-ink-3 disabled:cursor-not-allowed"
                    >
                        {t.markAll}
                    </button>
                </header>

                <div className="flex-1 overflow-y-auto" aria-live="polite" aria-atomic="false">
                    {isLoading && (
                        <p className="px-4 py-8 text-center text-sm text-ink-3">
                            {t.loading}
                        </p>
                    )}
                    {isError && (
                        <p className="px-4 py-8 text-center text-sm text-bad">
                            {t.loadError}
                        </p>
                    )}
                    {!isLoading && !isError && (notifications?.length ?? 0) === 0 && (
                        <p className="px-4 py-8 text-center text-sm text-ink-3">
                            {t.empty}
                        </p>
                    )}
                    {notifications?.map((notification) => (
                        <NotificationCard
                            key={notification.id}
                            notification={notification}
                            onRead={handleReadNotification}
                            onNavigate={onRequestClose}
                            onDelete={() => deleteMutation.mutate(notification.id)}
                            deleting={deleteMutation.isPending && deleteMutation.variables === notification.id}
                            markingRead={markAllAsReadMutation.isPending || (markAsReadMutation.isPending && markAsReadMutation.variables === notification.id)}
                        />
                    ))}
                </div>
            </div>
        </>
    );
}
