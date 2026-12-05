import { courseName } from "@/features/skills/constants/course";
import { useHydrated } from "@/shared/hooks/use-hydrated";

const ru = {
    guidebook: "Справочник",
    companies: "Компании", myTeam: "Моя команда", directory: "Состав команды", people: "Сотрудники",
    leaders: "Руководители", colleagues: "Коллеги", employee: "Сотрудник", leader: "Руководитель",
    you: "Вы", searchMembers: "Поиск по имени", noMatches: "Участников с таким именем нет.",
    noLeader: "В команде пока нет руководителя.", noColleagues: "Других сотрудников пока нет.",
    overview: "Обзор", homeworkTab: "Мои ДЗ", stats: "Мои результаты", lessonsDone: "Пройдено уроков",
    average: "Средняя точность", courseProgress: "Прогресс по курсу", block: "Блок",
    noLessons: "В курсе пока нет уроков.", backToHomework: "Вернуться к моим ДЗ",
    homework: "Домашние задания", noHomework: "Пока нет активных заданий", noHomeworkHint: "Новые задания от руководителя появятся здесь.",
    assignmentUnavailable: "Это задание больше недоступно.", completedHomework: "Выполнено", closedHomework: "Задание закрыто", availableFrom: "Откроется",
    due: "До", late: "Срок прошёл", noDeadline: "Без срока", attempts: "Попыток",
    best: "Лучший результат", threshold: "Попробуйте ещё раз", assigned: "Назначено", started: "В работе",
    training: "Обучение", course: courseName.ru, reviews: "Мои разборы", analytics: "Результаты по этапам продаж", unassignedStage: "без этапа продаж — упражнение удалено из библиотеки",
    manage: "Управление командой", assign: "Выдать задание", allAssignments: "Все задания",
    dialogues: "Разговоры команды", managePeople: "Управление сотрудниками",
    progress: "Выполнение заданий", total: "Выдано сотрудникам", done: "Выполнено", remaining: "Осталось",
    noProgress: "Выдайте первое задание, чтобы увидеть прогресс команды.", results: "Результаты организации",
    loading: "Загрузка…", error: "Не удалось загрузить данные.", retry: "Повторить",
    login: "Войти", noOrg: "Для просмотра команды нужна организация.",
    locale: "ru-RU", content: { lesson_version: "Перейти к уроку", dialog_scenario: "Начать практику", reference_material: "Читать материал" },
};
const en: typeof ru = {
    guidebook: "Guidebook",
    companies: "Companies", myTeam: "My team", directory: "Team directory", people: "People",
    leaders: "Team leads", colleagues: "Colleagues", employee: "Team member", leader: "Team lead",
    you: "You", searchMembers: "Search by name", noMatches: "No team members match that name.",
    noLeader: "Your team has no lead yet.", noColleagues: "There are no other team members yet.",
    overview: "Overview", homeworkTab: "My homework", stats: "My results", lessonsDone: "Lessons completed",
    average: "Average accuracy", courseProgress: "Course progress", block: "Block",
    noLessons: "There are no lessons in the course yet.", backToHomework: "Back to my homework",
    homework: "Homework assignments", noHomework: "No active assignments", noHomeworkHint: "New assignments from your lead will appear here.",
    assignmentUnavailable: "This assignment is no longer available.", completedHomework: "Completed", closedHomework: "Assignment closed", availableFrom: "Opens",
    due: "Due", late: "Overdue", noDeadline: "No deadline", attempts: "Attempts",
    best: "Best score", threshold: "Try again", assigned: "Assigned", started: "In progress",
    training: "Learning", course: courseName.en, reviews: "My reviews", analytics: "Results by sales stage", unassignedStage: "without a sales stage because the exercise was removed from the library",
    manage: "Manage team", assign: "Assign work", allAssignments: "All assignments",
    dialogues: "Team conversations", managePeople: "Manage people",
    progress: "Assignment completion", total: "Assigned to members", done: "Completed", remaining: "Remaining",
    noProgress: "Issue the first assignment to see team progress.", results: "Organization results",
    loading: "Loading…", error: "Couldn’t load data.", retry: "Try again",
    login: "Sign in", noOrg: "Join an organization to see your team.",
    locale: "en-US", content: { lesson_version: "Open lesson", dialog_scenario: "Start practice", reference_material: "Read material" },
};
export function useTeamCopy() {
    return useHydrated() && navigator.language.toLowerCase().startsWith("en") ? en : ru;
}
