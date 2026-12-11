import { courseName } from "@/features/skills/constants/course";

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
    training: "Обучение", course: courseName, reviews: "Мои разборы", analytics: "Результаты по этапам продаж", unassignedStage: "без этапа продаж — упражнение удалено из библиотеки",
    manage: "Управление командой", assign: "Выдать задание", allAssignments: "Все задания",
    dialogues: "Разговоры команды", managePeople: "Управление сотрудниками",
    progress: "Выполнение заданий", total: "Выдано сотрудникам", done: "Выполнено", remaining: "Осталось",
    noProgress: "Выдайте первое задание, чтобы увидеть прогресс команды.", results: "Результаты организации",
    loading: "Загрузка…", error: "Не удалось загрузить данные.", retry: "Повторить",
    login: "Войти", noOrg: "Для просмотра команды нужна организация.",
    locale: "ru-RU", content: { lesson_version: "Перейти к уроку", dialog_scenario: "Начать практику", reference_material: "Читать материал" },
};

export function useTeamCopy() {
    return ru;
}
