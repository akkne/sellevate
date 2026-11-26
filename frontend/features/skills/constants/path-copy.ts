export const pathCopy = {
    ru: {
        path: "Путь обучения", skills: "Мои навыки", mastered: "Освоено навыков",
        choose: "Выбрать навык", close: "Закрыть", lessons: "Уроки навыка", lesson: "Урок",
        progress: "Прогресс", accuracy: "Точность", complete: "Пройдено", remaining: "Осталось",
        theory: "Теория", practice: "Практика", result: "Результат",
        available: "Доступен", in_progress: "В процессе", completed: "Завершён", locked: "Заблокирован",
        start: "Начать урок", resume: "Продолжить", repeat: "Повторить", next: "Следующий урок",
        loading: "Загрузка", retry: "Повторить", treeError: "Не удалось загрузить путь обучения",
        skillsError: "Не удалось загрузить навыки", lessonError: "Не удалось загрузить уроки навыка",
        retryHint: "Проверь соединение и попробуй ещё раз.", noSkills: "Пока нет активных навыков",
        add: "Добавить навык в профиле", noLessons: "Уроки пока не добавлены",
        unsaved: "Выбор навыков не сохранился. Сейчас открыт базовый навык.",
        selectInProfile: "Выбрать навыки в профиле", dismiss: "Скрыть сообщение",
        stages: { preparation: "Подготовка", discovery: "Выявление потребности и оффер", engagement: "Контент и коммуникация", closing: "Закрытие сделки", retention: "Удержание", general: "Другое" },
    },
    en: {
        path: "Learning path", skills: "My skills", mastered: "Skills mastered",
        choose: "Choose a skill", close: "Close", lessons: "Skill lessons", lesson: "Lesson",
        progress: "Progress", accuracy: "Accuracy", complete: "Completed", remaining: "Remaining",
        theory: "Theory", practice: "Practice", result: "Score",
        available: "Available", in_progress: "In progress", completed: "Completed", locked: "Locked",
        start: "Start lesson", resume: "Continue", repeat: "Review", next: "Next lesson",
        loading: "Loading", retry: "Try again", treeError: "Couldn’t load the learning path",
        skillsError: "Couldn’t load skills", lessonError: "Couldn’t load lessons for this skill",
        retryHint: "Check your connection and try again.", noSkills: "No active skills yet",
        add: "Add a skill in your profile", noLessons: "No lessons yet",
        unsaved: "Your skill selection wasn’t saved. The core skill is available.",
        selectInProfile: "Choose skills in your profile", dismiss: "Dismiss message",
        stages: { preparation: "Preparation", discovery: "Discovery and offer", engagement: "Content and communication", closing: "Closing", retention: "Retention", general: "Other" },
    },
};

export type PathCopy = typeof pathCopy.ru;
