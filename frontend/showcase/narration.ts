import { execFileSync } from "node:child_process";
import { createHash } from "node:crypto";
import { existsSync, mkdirSync, readFileSync, renameSync } from "node:fs";
import { join } from "node:path";
import { fileURLToPath } from "node:url";
import type { Plugin } from "vite";
import { companies } from "./data/organizations";

// Only the scripted buyer's lines go through the local system voice during the optional build.
// Changing a line invalidates just its own audio. The live microphone never reaches this code.
export function narration(prepare: boolean): Plugin {
    const cache = fileURLToPath(new URL("../../.local-run/narration/", import.meta.url));
    const tracks = new Map<string, { path: string; url: string }>();
    const lines = new Set(companies.flatMap(company => [
        ...company.lessons.map(([line]) => line),
        ...company.scenarios.flatMap(scenario => scenario.turns.flatMap(turn =>
            turn.objection ? [turn.client, turn.objection] : [turn.client])),
    ]));
    if (prepare) {
        if (process.platform !== "darwin") throw new Error("Для подготовки озвучки нужна macOS. Запустите npm run demo:build.");
        mkdirSync(cache, { recursive: true });
    }
    for (const text of lines) {
        const name = `line-${createHash("sha256").update(text).digest("hex").slice(0, 24)}.wav`;
        const path = join(cache, name);
        if (!existsSync(path) && prepare) {
            const temp = path + ".tmp.wav";
            const spoken = text.replaceAll("м³", "кубометров").replaceAll("₽", "рублей").replaceAll("кг", "килограммов");
            execFileSync("/usr/bin/say", ["-v", "Milena", "-r", "177", "--file-format", "WAVE",
                "--data-format", "LEI16@22050", "-o", temp, spoken], { timeout: 20_000 });
            renameSync(temp, path);
        }
        if (existsSync(path)) tracks.set(text, { path, url: `audio/${name}` });
    }
    if (prepare) console.log(`Озвучено реплик — ${tracks.size} из ${lines.size}.`);
    return {
        name: "local-narration",
        config: () => ({ define: {
            __DEMO_LINES__: JSON.stringify(Object.fromEntries(Array.from(tracks, ([text, { url }]) => [text, "/" + url]))),
        } }),
        buildStart() {
            for (const { path, url } of tracks.values()) {
                this.emitFile({ type: "asset", fileName: url, source: readFileSync(path) });
            }
        },
    };
}
