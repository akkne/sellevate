import { cpSync, writeFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
import { lessonQuestion, lessons } from "./course";
import { companies } from "./data/organizations";
import { briefs } from "./data/briefs";
import { library } from "./knowledge";

const here = (path: string) => fileURLToPath(new URL(path, import.meta.url));

export default defineConfig({
    root: here("./"),
    envDir: false,
    publicDir: here("../public"),
    resolve: { alias: { "@": here("../") } },
    plugins: [react(), {
        name: "showcase-materials",
        writeBundle() {
            for (const file of ["logo.svg", "skill-covers"]) {
                cpSync(here(`../public/${file}`), here(`../../.local-run/demo/${file}`), { recursive: true });
            }
            // Outside the public directory. No browser-supplied prompt, profile or answer key.
            const reference = companies.map(company => ({
                id: company.id, name: company.name, description: company.description,
                products: company.products, materials: library(company),
                cases: company.scenarios.map(({ partner, situation, goal, turns }, index) => ({
                    partner, situation, goal, facts: briefs[company.id][index][0], voice: briefs[company.id][index][1],
                    checks: turns.flatMap(turn => turn.checks), advice: turns.map(turn => turn.advice),
                })),
                lessons: lessons.map((title, index) => {
                    const [client, cue, , , explanation] = lessonQuestion(company, index);
                    return { title, client, cue, explanation };
                }),
            }));
            writeFileSync(here("../../.local-run/reference.json"), JSON.stringify(reference));
        },
    }],
    build: { copyPublicDir: false, outDir: here("../../.local-run/demo"), emptyOutDir: true, assetsInlineLimit: 0 },
});
