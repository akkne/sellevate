import { getStageMeta, SKILL_STAGES, type SkillStageMeta } from "./skill-stages";

export const pathCopy = {
    ru: {
        path: "Путь обучения",
        lessons: "Уроки курса", lesson: "Урок",
        blocks: "Блоки", block: "Блок", intro: "Введение",
        blockLessons: "Уроки блока", introLessons: "Вводные уроки", blockError: "Не удалось загрузить блоки курса",
        progress: "Прогресс", accuracy: "Точность", complete: "Пройдено",
        theory: "Теория", practice: "Практика", result: "Результат",
        available: "Доступен", in_progress: "В процессе", completed: "Завершён", locked: "Заблокирован",
        start: "Начать урок", resume: "Продолжить", repeat: "Повторить", next: "Следующий урок",
        loading: "Загрузка", retry: "Повторить", treeError: "Не удалось загрузить путь обучения",
        skillsError: "Не удалось загрузить навыки", lessonError: "Не удалось загрузить уроки курса",
        retryHint: "Проверь соединение и попробуй ещё раз.", noSkills: "Курс пока не добавлен", noLessons: "Уроки пока не добавлены",
        stages: { preparation: "Подготовка", discovery: "Выявление потребности и оффер", engagement: "Контент и коммуникация", closing: "Закрытие сделки", retention: "Удержание", general: "Другое" },
    },
    en: {
        path: "Learning path",
        lessons: "Course lessons", lesson: "Lesson",
        blocks: "Blocks", block: "Block", intro: "Introduction",
        blockLessons: "Block lessons", introLessons: "Introductory lessons", blockError: "Couldn’t load the course blocks",
        progress: "Progress", accuracy: "Accuracy", complete: "Completed",
        theory: "Theory", practice: "Practice", result: "Score",
        available: "Available", in_progress: "In progress", completed: "Completed", locked: "Locked",
        start: "Start lesson", resume: "Continue", repeat: "Review", next: "Next lesson",
        loading: "Loading", retry: "Try again", treeError: "Couldn’t load the learning path",
        skillsError: "Couldn’t load skills", lessonError: "Couldn’t load the course lessons",
        retryHint: "Check your connection and try again.", noSkills: "No course has been added yet", noLessons: "No lessons yet",
        stages: { preparation: "Preparation", discovery: "Discovery and offer", engagement: "Content and communication", closing: "Closing", retention: "Retention", general: "Other" },
    },
};

export type PathCopy = typeof pathCopy.ru;

export function pathStageLabel(key: string, stages: readonly SkillStageMeta[], copy: PathCopy) {
    const stage = getStageMeta(key, stages);
    if (stages.includes(stage) && !SKILL_STAGES.includes(stage)) return stage.label;
    return copy.stages[stage.key as keyof PathCopy["stages"]] ?? copy.stages.general;
}
