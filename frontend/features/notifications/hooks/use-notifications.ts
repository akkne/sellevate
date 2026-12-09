import { useQuery, useMutation, useQueryClient } from "@tanstack/react-query";
import { apiClient } from "@/shared/api/api-client";
import { clientLogger } from "@/shared/utils/client-logger";
import { useNotificationCopy } from "./use-notification-copy";
import { toast } from "@/features/notifications/store/toast-store";

export type NotificationTypeKey =
    | "FriendRequestReceived"
    | "FriendRequestAccepted"
    | "ChatMessageReceived"
    | "AssignmentIssued"
    | "AssignmentDeadlineApproaching"
    | "AssignmentReminder"
    | "AssignmentDeadlineDigest"
    | "DialogReviewCommented"
    | "DialogReviewResolved"
    | "DialogReviewDisputed"
    | "DiscussReplyReceived"
    | "CompanyFollowUpDue"
    | "UserWelcome";

export interface NotificationData {
    id: string;
    notificationType: NotificationTypeKey;
    title: string;
    body: string;
    actionUrl: string | null;
    relatedEntityId: string | null;
    isRead: boolean;
    createdAt: string;
    readAt: string | null;
}

export interface UnreadNotificationCountData {
    count: number;
}

const NOTIFICATIONS_LIST_QUERY_KEY = ["notifications"] as const;
const NOTIFICATIONS_UNREAD_COUNT_QUERY_KEY = ["notificationsUnreadCount"] as const;
const UNREAD_COUNT_POLLING_INTERVAL_MILLISECONDS = 20000;
const LIST_POLLING_INTERVAL_MILLISECONDS = 30000;

export function useNotifications(enabled = true) {
    return useQuery({
        queryKey: NOTIFICATIONS_LIST_QUERY_KEY,
        queryFn: () => apiClient.get<NotificationData[]>("/notifications?limit=20&includeRead=true"),
        enabled,
        refetchInterval: LIST_POLLING_INTERVAL_MILLISECONDS,
    });
}

export function useUnreadNotificationCount() {
    return useQuery({
        queryKey: NOTIFICATIONS_UNREAD_COUNT_QUERY_KEY,
        queryFn: () => apiClient.get<UnreadNotificationCountData>("/notifications/unread-count"),
        refetchInterval: UNREAD_COUNT_POLLING_INTERVAL_MILLISECONDS,
    });
}

function useRefreshInbox() {
    const queryClient = useQueryClient();
    return () => Promise.all([
        queryClient.invalidateQueries({ queryKey: NOTIFICATIONS_LIST_QUERY_KEY }),
        queryClient.invalidateQueries({ queryKey: NOTIFICATIONS_UNREAD_COUNT_QUERY_KEY }),
    ]);
}

export function useMarkNotificationAsRead() {
    const t = useNotificationCopy();
    const refreshInbox = useRefreshInbox();

    return useMutation({
        mutationFn: (notificationId: string) =>
            apiClient.put<void>(`/notifications/${notificationId}/read`, {}, { keepalive: true }),
        onSuccess: refreshInbox,
        onError: (error, notificationId) => {
            clientLogger.warn("Failed to mark notification as read", {
                notificationId,
                error: (error as Error).message,
            });
            toast.error(t.readError);
        },
    });
}

export function useMarkAllNotificationsAsRead() {
    const t = useNotificationCopy();
    const refreshInbox = useRefreshInbox();

    return useMutation({
        mutationFn: () => apiClient.put<void>("/notifications/read-all", {}),
        onSuccess: refreshInbox,
        onError: (error) => {
            clientLogger.warn("Failed to mark all notifications as read", {
                error: (error as Error).message,
            });
            toast.error(t.readAllError);
        },
    });
}

export function useDeleteNotification() {
    const t = useNotificationCopy();
    const refreshInbox = useRefreshInbox();

    return useMutation({
        mutationFn: (id: string) => apiClient.delete<void>(`/notifications/${id}`),
        onSuccess: refreshInbox,
        onError: () => toast.error(t.deleteError),
    });
}
