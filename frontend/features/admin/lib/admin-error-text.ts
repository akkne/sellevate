import { getAdminText } from "./admin-language";
import { ADMIN_MESSAGES_RU, type AdminMessage } from "./admin-messages";

// Only these server diagnostics contain values. Capture the complete field, slug or ID verbatim.
const serverMessages: readonly [RegExp, AdminMessage][] = [
    [/^Request timed out after (.+)ms$/, "Request timed out after {0}ms"],
    [/^Lesson '(.+)' not found\.$/, "Lesson '{0}' not found."],
    [/^Skill '(.+)' not found\.$/, "Skill '{0}' not found."],
    [/^Topic '(.+)' not found\.$/, "Topic '{0}' not found."],
    [/^Skill with iconicName '(.+)' already exists\.$/, "Skill with iconicName '{0}' already exists."],
    [/^Topic with iconicName '(.+)' already exists\.$/, "Topic with iconicName '{0}' already exists."],
    [/^Stage with key '(.+)' already exists$/, "Stage with key '{0}' already exists"],
    [/^Unknown role: (.+)$/, "Unknown role: {0}"],
    [/^(.+) of the named exercises do not belong to this lesson\.$/, "{0} of the named exercises do not belong to this lesson."],
];

export function formatAdminError(message: string, tr = getAdminText()): string {
    if (Object.hasOwn(ADMIN_MESSAGES_RU, message)) return tr(message as AdminMessage);
    for (const [pattern, key] of serverMessages) {
        const match = pattern.exec(message);
        if (match) return tr(key, ...match.slice(1));
    }
    return message;
}
