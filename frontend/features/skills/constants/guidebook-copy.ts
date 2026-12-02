import { useHydrated } from "@/shared/hooks/use-hydrated";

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
    placeholder: "Техника, тег, навык…",
    skills: "Фильтр по навыку",
    all: "Все",
    team: "От команды",
    tags: "Выбранные теги",
    filterTag: "Фильтр по тегу",
    removeTag: "Убрать тег",
    clearTags: "Очистить",
    technique: "Техника",
    read: "Читать",
    new: "НОВОЕ",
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
    noResults: "Ничего не найдено",
    empty: "Здесь появятся техники из обучения",
    emptyHint: "Можно открыть справочник снова после получения материалов.",
    filterHint: "Попробуй другой запрос или навык",
    loading: "Загружаем техники",
    detailLoading: "Загружаем текст",
    error: "Не удалось загрузить техники",
    detailError: "Не удалось открыть технику",
    skillError: "Не удалось загрузить навыки",
    retry: "Повторить",
    retryHint: "Проверь подключение и попробуй ещё раз.",
    seenError: "Не удалось сохранить отметку о прочтении.",
};

export type GuidebookCopy = typeof ru;

const en: GuidebookCopy = {
    title: "Technique guidebook",
    count: (value) => `${value ?? "—"} ${value === 1 ? "technique" : "techniques"}`,
    mastered: "mastered",
    search: "Search techniques",
    placeholder: "Technique, tag, skill…",
    skills: "Filter by skill",
    all: "All",
    team: "From your team",
    tags: "Selected tags",
    filterTag: "Filter by tag",
    removeTag: "Remove tag",
    clearTags: "Clear",
    technique: "Technique",
    read: "Read",
    new: "NEW",
    difficulty: ["Beginner", "Practitioner", "Advanced", "Expert"],
    mastery: "Mastery level",
    level: "Level",
    notStarted: "Not started",
    close: "Close panel",
    how: "How it works",
    example: "Case study",
    dialogue: "Sample conversation",
    seller: "You",
    customer: "Customer",
    practice: "Practice this technique",
    noResults: "No matches found",
    empty: "Your learning techniques will appear here",
    emptyHint: "Check back when you receive learning materials.",
    filterHint: "Try a different search or skill",
    loading: "Loading techniques",
    detailLoading: "Loading article",
    error: "Couldn’t load techniques",
    detailError: "Couldn’t open this technique",
    skillError: "Couldn’t load skills",
    retry: "Try again",
    retryHint: "Check your connection and try again.",
    seenError: "Couldn’t save your reading progress.",
};

export function useGuidebookCopy() {
    return useHydrated() && navigator.language.toLowerCase().startsWith("en") ? en : ru;
}
