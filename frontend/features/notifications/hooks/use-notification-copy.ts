const ru = {
    locale: "ru", title: "Уведомления", markAll: "Отметить всё как прочитанное",
    markRead: "Отметить как прочитанное", remove: "Удалить уведомление",
    deleteError: "Не удалось удалить уведомление",
    unread: (count: number) => `Непрочитанных уведомлений: ${count}`,
    loading: "Загрузка…", loadError: "Не удалось загрузить уведомления", empty: "Пока нет уведомлений",
    readError: "Не удалось отметить уведомление прочитанным", readAllError: "Не удалось отметить все уведомления прочитанными",
    message: "Новое сообщение", from: (name: string) => `От: ${name}`, homework: "Новое домашнее задание",
    justNow: "только что",
    allReviews: "Все разборы", reviewUnavailable: "Этот разбор больше недоступен.",
};

export function useNotificationCopy() {
    return ru;
}
