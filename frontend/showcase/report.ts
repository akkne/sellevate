import { passingScore, skills, type Company } from "./domain";
import { percent, type Summary } from "./metrics";
import { longDate } from "./time";

export const reportHeaders = ["Сотрудник", ...skills, "Средняя", "Практика", "Уроки¹", "Экзамены²"];

export function reportRows(data: Summary) {
    return data.people.map(row => [
        row.person.name, ...row.skills.map(percent), percent(row.score), row.calls.length,
        row.attempts.filter(a => a.kind === "lesson").length,
        `${row.exams.filter(a => a.score >= passingScore).length} из ${row.exams.length}`,
    ]);
}

export const reportNotes = "¹ Попытки в уроках. ² Экзамены с результатом от 80% из всех попыток сдачи. Прочерк означает отсутствие данных.";

export function reportCsv(data: Summary, company: Company, group: string) {
    const rows = [
        ["Sellevate", "Синтетические данные", company.name, group, longDate(data.from), longDate(data.now)],
        ["Средняя оценка тренировок", percent(data.average), "Тренировок", data.calls.length, "Участников", data.trained],
        reportHeaders, ...reportRows(data), [reportNotes],
    ];
    return "\uFEFF" + rows.map(row => row.map(cell => `"${String(cell).replaceAll('"', '""')}"`).join(";")).join("\r\n");
}
