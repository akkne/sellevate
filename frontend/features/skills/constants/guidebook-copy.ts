const ruPlural = new Intl.PluralRules("ru");

const ru = {
    title: "Справочник техник",
    count: (value: number | undefined) => {
        if (value == null) return "— техник";
        const form = ruPlural.select(value);
        return `${value} ${form === "one" ? "техника" : form === "few" ? "техники" : "техник"}`;
    },
    mastered: "освоено",
    search: "Поиск техник",
    language: "ru",
    placeholder: "Что хочешь улучшить?",
    recommend: "Подобрать с ИИ",
    recommending: "Ищем технику для твоей цели…",
    recommended: "ИИ рекомендует",
    openTechnique: "Открыть технику",
    noRecommendation: "В справочнике пока нет подходящей техники. Попробуй описать другую ситуацию.",
    recommendationError: "Не удалось подобрать технику. Попробуй ещё раз.",
    recommendationLimit: "Лимит ИИ исчерпан. Попробуй позже или найди технику по словам.",
    team: "От команды",
    tags: "Выбранные теги",
    filterTag: "Фильтр по тегу",
    removeTag: "Убрать тег",
    clearTags: "Очистить",
    technique: "Техника",
    read: "Читать",
    difficulty: ["Начальный", "Практический", "Продвинутый", "Экспертный"],
    mastery: "Уровень мастерства",
    level: "Уровень",
    notStarted: "Не начато",
    close: "Закрыть панель",
    how: "Как это работает",
    example: "Кейс",
    dialogue: "Пример диалога",
    seller: "Ты",
    customer: "Клиент",
    practice: "Отработать технику",
    backToTechnique: "Вернуться к технике",
    lessonHome: "Sellevate — на главную",
    confirmHome: "Вы точно хотите вернуться на главную?",
    lessonRestart: "При следующем открытии урок начнётся сначала.",
    stayInLesson: "Закрыть окно и остаться в уроке",
    stay: "Остаться в уроке",
    goHome: "На главную",
    practiceComplete: "Практика завершена",
    practiceEmpty: "В этом уроке пока нет практических заданий.",
    practiceError: "Не удалось загрузить практику",
    accuracy: "Точность",
    duration: "Время",
    noResults: "Ничего не найдено",
    empty: "Здесь появятся техники из обучения",
    emptyHint: "Можно открыть справочник снова после получения материалов.",
    filterHint: "Для поиска по цели нажми «Подобрать с ИИ».",
    loading: "Загружаем техники",
    detailLoading: "Загружаем текст",
    error: "Не удалось загрузить техники",
    detailError: "Не удалось открыть технику",
    retry: "Повторить",
    retryHint: "Проверь подключение и попробуй ещё раз.",
    continueLesson: "Дальше",
    saveProgressError: "Не удалось сохранить прогресс. Попробуй ещё раз.",
    seenError: "Не удалось сохранить отметку о прочтении.",
};

export type GuidebookCopy = typeof ru;

export function useGuidebookCopy() {
    return ru;
}
