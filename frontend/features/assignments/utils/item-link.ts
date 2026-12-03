import type { ActiveAssignmentItem } from "../hooks/use-assignments";

export const HOMEWORK_PATH = "/team/homework";

export function assignmentItemHref(item: ActiveAssignmentItem): string | null {
    switch (item.kind) {
        case "lesson_version": return item.lessonId ? `/session/${item.lessonId}?exit=${encodeURIComponent(HOMEWORK_PATH)}` : null;
        case "dialog_scenario": return "/dialog";
        case "reference_material": return `/reference/${item.reference}`;
        default: return null;
    }
}
