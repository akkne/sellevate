import { useHydrated } from "@/shared/hooks/use-hydrated";

const ru = {
    locale: "ru", title: "Уведомления", markAll: "Отметить всё как прочитанное",
    unread: (count: number) => `Непрочитанных уведомлений: ${count}`,
    loading: "Загрузка…", loadError: "Не удалось загрузить уведомления", empty: "Пока нет уведомлений",
    readError: "Не удалось отметить уведомление прочитанным", readAllError: "Не удалось отметить все уведомления прочитанными",
    message: "Новое сообщение", from: (name: string) => `От: ${name}`, homework: "Новое домашнее задание",
    justNow: "только что",
    allReviews: "Все разборы", reviewUnavailable: "Этот разбор больше недоступен.",
};
const en: typeof ru = {
    locale: "en", title: "Notifications", markAll: "Mark all as read",
    unread: (count) => `Unread notifications: ${count}`,
    loading: "Loading…", loadError: "Couldn’t load notifications", empty: "No notifications yet",
    readError: "Couldn’t mark the notification as read", readAllError: "Couldn’t mark all notifications as read",
    message: "New message", from: (name) => `From: ${name}`, homework: "New homework assignment",
    justNow: "just now",
    allReviews: "All reviews", reviewUnavailable: "This review is no longer available.",
};

export function useNotificationCopy() {
    return useHydrated() && navigator.language.toLowerCase().startsWith("en") ? en : ru;
}
