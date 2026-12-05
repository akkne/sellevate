import { ADMIN_MESSAGES_RU, type AdminMessage } from "./admin-messages";
import { getAdminLanguage, type AdminLanguage } from "./admin-language-preference";

function translator(language: AdminLanguage) {
    function translate(message: AdminMessage, ...values: (string | number)[]) {
        const pattern: string = language === "ru" ? ADMIN_MESSAGES_RU[message] : message;
        return values.length ? pattern.replace(/\{(\d+)\}/g, (_, index: string) => String(values[Number(index)])) : pattern;
    }

    return Object.assign(translate, {
        language,
        locale: language === "ru" ? "ru-RU" : "en-GB",
    });
}

const translations = { ru: translator("ru"), en: translator("en") };
export type AdminText = typeof translations.ru;
export function getAdminText(language = getAdminLanguage()): AdminText {
    return translations[language];
}

/** Mutation notifications use the language selected when the response arrives. */
export function translateAdminMessage(message: AdminMessage, ...values: (string | number)[]) {
    return getAdminText()(message, ...values);
}
