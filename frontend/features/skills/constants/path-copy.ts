import { courseName } from "./course";

export const pathCopy = {
    name: courseName,
    lessons: "Уроки курса", lesson: "Урок",
    blocks: "Блоки", block: "Блок",
    blockLessons: "Уроки блока", blockError: "Не удалось загрузить блоки курса",
    progress: "Прогресс", accuracy: "Точность", complete: "Пройдено",
    theory: "Теория", practice: "Практика", result: "Результат",
    available: "Доступен", in_progress: "В процессе", completed: "Завершён", locked: "Заблокирован",
    start: "Начать урок", resume: "Продолжить", repeat: "Повторить", next: "Следующий урок",
    loading: "Загрузка", retry: "Повторить", treeError: "Не удалось загрузить путь обучения",
    skillsError: "Не удалось загрузить навыки", lessonError: "Не удалось загрузить уроки курса",
    retryHint: "Проверь соединение и попробуй ещё раз.", noSkills: "Курс пока не добавлен", noLessons: "Уроки пока не добавлены",
};

export type PathCopy = typeof pathCopy;
