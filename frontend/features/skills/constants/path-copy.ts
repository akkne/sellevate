import { courseName } from "./course";

export const pathCopy = {
    ru: {
        name: courseName.ru,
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
    },
    en: {
        name: courseName.en,
        lessons: "Course lessons", lesson: "Lesson",
        blocks: "Blocks", block: "Block",
        blockLessons: "Block lessons", blockError: "Couldn’t load the course blocks",
        progress: "Progress", accuracy: "Accuracy", complete: "Completed",
        theory: "Theory", practice: "Practice", result: "Score",
        available: "Available", in_progress: "In progress", completed: "Completed", locked: "Locked",
        start: "Start lesson", resume: "Continue", repeat: "Review", next: "Next lesson",
        loading: "Loading", retry: "Try again", treeError: "Couldn’t load the learning path",
        skillsError: "Couldn’t load skills", lessonError: "Couldn’t load the course lessons",
        retryHint: "Check your connection and try again.", noSkills: "No course has been added yet", noLessons: "No lessons yet",
    },
};

export type PathCopy = typeof pathCopy.ru;
