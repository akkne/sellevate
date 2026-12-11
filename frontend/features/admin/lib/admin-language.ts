import { ADMIN_MESSAGES_RU, type AdminMessage } from "./admin-messages";

export function translateAdminMessage(message: AdminMessage, ...values: (string | number)[]) {
    const pattern: string = ADMIN_MESSAGES_RU[message];
    return values.length ? pattern.replace(/\{(\d+)\}/g, (_, index: string) => String(values[Number(index)])) : pattern;
}

const adminText = Object.assign(translateAdminMessage, { locale: "ru-RU" });
export type AdminText = typeof adminText;

export function getAdminText(): AdminText {
    return adminText;
}
