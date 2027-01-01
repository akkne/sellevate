import type { Company, Person } from "../domain";
import { roles } from "../domain";
import { freight } from "./freight";
import { homes } from "./homes";
import { software } from "./software";

export const companies: Company[] = [freight, homes, software];

export function roster(company: Company): Person[] {
    return company.names.map((name, i) => {
        const role = i === 0 ? "director" : i === 1 ? "coach" : "rep";
        return {
            id: `${company.id}-${i}`, name, role,
            title: role !== "rep" ? roles[role] : (i - 2) % 8 === 0 ? "Руководитель группы" : company.job,
            squad: role === "rep" ? Math.floor((i - 2) / 8) : null,
        };
    });
}
