export const courseSlug = "sales-basics";

export const courseName = {
    ru: "Обучение by Sellevate",
    en: "Training by Sellevate",
};

const englishBlockTitles = new Map([
    ["Вести разговор по телефону", "Lead a phone conversation"],
    ["Понять, что важно клиенту", "Find out what matters to the customer"],
    ["Предложить подходящее решение", "Offer the right solution"],
    ["Завершить звонок и выполнить обещанное", "Close the call and follow through"],
]);

export function courseBlockTitle(title: string, english: boolean) {
    return english ? englishBlockTitles.get(title) ?? title : title;
}
