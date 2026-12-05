import { useHydrated } from "@/shared/hooks/use-hydrated";

const ru = {
    users: "Пользователи", teams: "Команды", team: "Команда", role: "Роль в команде", platformRole: "Роль на платформе",
    employee: "Сотрудник", leader: "Руководитель", personal: "Без команды", allTeams: "Все команды",
    name: "Название", slug: "Адрес (необязательно)", createTeam: "Создать команду", teamCreated: "Команда создана",
    manageMembers: "Назначить руководителей и сотрудников", find: "Поиск по имени или почте",
    save: "Сохранить команду", saving: "Сохраняем…", saved: "Состав команды обновлён.",
    error: "Не удалось изменить команду. Проверьте её статус и повторите попытку.",
    createError: "Не удалось создать команду. Проверьте название и адрес.", noResults: "Пользователи не найдены.",
    displayName: "Имя", provider: "Способ входа", registered: "Дата регистрации", manage: "Управлять", view: "Открыть",
    userSettings: "Настройки пользователя", close: "Закрыть", photo: "Фото",
    emailVerified: "Почта подтверждена", emailUnverified: "Почта не подтверждена",
    customPhoto: "Используется загруженное фото.", defaultAvatar: "Используется стандартный аватар.",
    removePhoto: "Вернуть стандартный аватар", removingPhoto: "Удаляем фото…", saveName: "Сохранить",
    invalidDisplayName: "Введите от 2 до 50 символов.", ownRole: "Свою роль изменить нельзя.",
    account: "Учётная запись", persona: "Должность",
    loading: "Загрузка…", you: "вы", unverified: "не подтверждена", staff: "Раздел доступен сотрудникам платформы.",
    address: "Адрес", status: "Статус", active: "Действует", inviteLeader: "Пригласить руководителя", invite: "Пригласить",
    inviteSent: "Приглашение отправлено", leaderEmail: "Почта руководителя", resume: "Возобновить", suspend: "Приостановить",
    quota: "Квота", enterTeam: "Войти в команду", entries: "Последние входы в команды", noEntries: "История входов пуста.",
    reason: "Укажите причину входа для журнала", operationError: "Не удалось выполнить действие. Проверьте данные и повторите попытку.",
    chooseTeam: "Фильтр по команде", suspended: "приостановлена", legacyLeader: "Руководитель (прежняя роль)",
};
const en: typeof ru = {
    users: "Users", teams: "Teams", team: "Team", role: "Team role", platformRole: "Platform role",
    employee: "Employee", leader: "Team leader", personal: "No team", allTeams: "All teams",
    name: "Name", slug: "Slug (optional)", createTeam: "Create team", teamCreated: "Team created",
    manageMembers: "Assign team leaders and employees", find: "Search by name or email",
    save: "Save team", saving: "Saving…", saved: "Team membership updated.",
    error: "Couldn’t update the team. Check its status and try again.",
    createError: "Couldn’t create the team. Check its name and slug.", noResults: "No matching users.",
    displayName: "Display name", provider: "Sign-in method", registered: "Registered", manage: "Manage", view: "View",
    userSettings: "User settings", close: "Close", photo: "Photo",
    emailVerified: "Email verified", emailUnverified: "Email unverified",
    customPhoto: "Using a custom photo.", defaultAvatar: "Using a default avatar.",
    removePhoto: "Remove photo (reset to default)", removingPhoto: "Removing photo…", saveName: "Save",
    invalidDisplayName: "Enter 2–50 characters.", ownRole: "You cannot change your own role.",
    account: "Account", persona: "Persona",
    loading: "Loading…", you: "you", unverified: "unverified", staff: "This page is available to platform staff.",
    address: "Slug", status: "Status", active: "Active", inviteLeader: "Invite a team leader", invite: "Invite",
    inviteSent: "Invitation sent", leaderEmail: "Leader email", resume: "Resume", suspend: "Suspend",
    quota: "Quota", enterTeam: "Enter team", entries: "Recent team access", noEntries: "No team access recorded.",
    reason: "Enter the reason for the access log", operationError: "Couldn’t complete the action. Check the details and try again.",
    chooseTeam: "Filter by team", suspended: "suspended", legacyLeader: "Team leader (legacy role)",
};
export function usePlatformTeamCopy() {
    return useHydrated() && navigator.language.toLowerCase().startsWith("en") ? en : ru;
}
