"use client";

import { useNotificationCopy } from "@/features/notifications/hooks/use-notification-copy";
import { useRouter } from "next/navigation";
import {
    useMarkAllNotificationsAsRead,
    useMarkNotificationAsRead,
    useNotifications,
    type NotificationData,
} from "@/features/notifications/hooks/use-notifications";
import { NotificationCard } from "./notification-card";

interface NotificationPanelProps {
    isOpen: boolean;
    onRequestClose: () => void;
}

export function NotificationPanel({ isOpen, onRequestClose }: NotificationPanelProps) {
    const t = useNotificationCopy();
    const router = useRouter();
    const { data: notifications, isLoading, isError } = useNotifications(isOpen);
    const markAsReadMutation = useMarkNotificationAsRead();
    const markAllAsReadMutation = useMarkAllNotificationsAsRead();

    if (!isOpen) return null;

    const hasUnread = (notifications ?? []).some((notification) => !notification.isRead);

    function handleActivateNotification(notification: NotificationData) {
        if (!notification.isRead) {
            markAsReadMutation.mutate(notification.id);
        }
        onRequestClose();
        if (notification.actionUrl) {
            router.push(notification.actionUrl);
        }
    }

    function handleMarkAllAsRead() {
        markAllAsReadMutation.mutate();
    }

    return (
        <>
            <div
                aria-hidden
                className="fixed inset-0 z-40 md:hidden bg-black/30"
                onClick={onRequestClose}
            />
            {/* `top` must include the safe-area inset: the mobile topbar is
                56px + env(safe-area-inset-top) tall, so a flat top-14 laid the panel over
                the topbar's own buttons — including the bell that closes it. */}
            <div
                role="dialog"
                aria-label={t.title}
                className="fixed top-[calc(56px+env(safe-area-inset-top))] right-0 left-0 md:absolute md:top-auto md:bottom-0 md:left-full md:right-auto md:ml-3 md:w-96 z-50 bg-surface border border-line rounded-[var(--r-md)] md:rounded-[var(--r-lg)] shadow-lg overflow-hidden max-h-[calc(100dvh-150px)] md:max-h-[80dvh] flex flex-col"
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
                            onActivate={handleActivateNotification}
                        />
                    ))}
                </div>
            </div>
        </>
    );
}
