import { useHydrated } from "@/shared/hooks/use-hydrated";

const ru = {
    locale: "ru", friends: "Друзья", chats: "Чаты", chat: "Чат", search: "Найти по нику или имени", myNick: "Мой ник",
    setNick: "Задать ник", edit: "Изменить", nickHint: "От 2 до 32 букв, цифр или знаков подчёркивания. Можно использовать кириллицу и латиницу.",
    taken: "Этот ник уже занят.", invalid: "Проверь формат ника.", saveError: "Не удалось сохранить ник.",
    save: "Сохранить", cancel: "Отменить", add: "Добавить", accept: "Принять", decline: "Отклонить",
    pending: "Заявка отправлена", requests: "Заявки", outgoing: "Исходящие", wants: "Хочет добавить тебя в друзья",
    remove: "Удалить из друзей", cancelRequest: "Отменить заявку", message: "Написать", loading: "Загрузка…",
    retry: "Повторить", noResults: "Никого не найдено. Для поиска вне команды введи полный @ник.", searchError: "Не удалось выполнить поиск.",
    requestsError: "Не удалось загрузить заявки.", friendsError: "Не удалось загрузить друзей.",
    noRequests: "Нет входящих заявок.", requestNoLongerPending: "Эта заявка больше не ожидает ответа.",
    acceptedRequests: "Принятые заявки", contactUnavailable: "Профиль больше недоступен.", profileError: "Не удалось загрузить профиль.", isFriend: "У вас в друзьях",
    chatsError: "Не удалось загрузить чаты.", historyError: "Не удалось загрузить сообщения.",
    noFriends: "Пока нет друзей", findFirst: "Введи полный @ник друга в поиске и отправь заявку.",
    noChats: "Здесь появятся твои переписки.", back: "Назад к чатам", first: "Напиши первое сообщение.",
    compose: "Напиши сообщение…", body: "Сообщение", send: "Отправить", activity: "Активность друзей",
    sendError: "Не удалось отправить сообщение.", openError: "Не удалось открыть чат.",
    requestError: "Не удалось отправить заявку.", acceptError: "Не удалось принять заявку.",
    cancelError: "Не удалось отменить заявку.", declineError: "Не удалось отклонить заявку.", removeError: "Не удалось удалить друга.",
};
const en: typeof ru = {
    locale: "en", friends: "Friends", chats: "Chats", chat: "Chat", search: "Find by nickname or name", myNick: "My nickname",
    setNick: "Set nickname", edit: "Edit", nickHint: "Use 2–32 Latin or Cyrillic letters, digits or underscores.",
    taken: "This nickname is taken.", invalid: "Check the nickname format.", saveError: "Couldn’t save your nickname.",
    save: "Save", cancel: "Cancel", add: "Add friend", accept: "Accept", decline: "Decline",
    pending: "Request sent", requests: "Requests", outgoing: "Sent requests", wants: "Wants to be your friend",
    remove: "Remove friend", cancelRequest: "Cancel request", message: "Message", loading: "Loading…",
    retry: "Try again", noResults: "No matches. To find someone outside your team, enter their full @nickname.", searchError: "Couldn’t search for people.",
    requestsError: "Couldn’t load requests.", friendsError: "Couldn’t load friends.",
    noRequests: "No incoming requests.", requestNoLongerPending: "This request is no longer pending.",
    acceptedRequests: "Accepted requests", contactUnavailable: "This profile is no longer available.", profileError: "Couldn’t load the profile.", isFriend: "Your friend",
    chatsError: "Couldn’t load chats.", historyError: "Couldn’t load messages.",
    noFriends: "No friends yet", findFirst: "Search for a friend’s full @nickname and send a request.",
    noChats: "Your conversations will appear here.", back: "Back to chats", first: "Send the first message.",
    compose: "Write a message…", body: "Message", send: "Send", activity: "Friend activity",
    sendError: "Couldn’t send the message.", openError: "Couldn’t open the chat.",
    requestError: "Couldn’t send the request.", acceptError: "Couldn’t accept the request.",
    cancelError: "Couldn’t cancel the request.", declineError: "Couldn’t decline the request.", removeError: "Couldn’t remove the friend.",
};

export function useFriendCopy() {
    return useHydrated() && navigator.language.toLowerCase().startsWith("en") ? en : ru;
}
