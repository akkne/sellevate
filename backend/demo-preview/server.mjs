import { spawn, spawnSync } from "node:child_process";
import { existsSync, readFileSync } from "node:fs";
import { delimiter, join, resolve } from "node:path";
import { fileURLToPath } from "node:url";
import { parseEnv } from "node:util";

export const root = fileURLToPath(new URL("../../", import.meta.url));
const project = join(root, "backend/demo-preview");
const dotnet = join(root, ".local-run/dotnet");
const executable = existsSync(join(dotnet, "dotnet")) ? join(dotnet, "dotnet") : "dotnet";

export function compile() {
    const build = spawnSync(executable, ["build", join(project, "Sellevate.Demo.csproj"), "-c", "Release", "--nologo", "-v:q"], {
        cwd: root, stdio: "inherit", env: { ...process.env, DOTNET_CLI_TELEMETRY_OPTOUT: "1" },
    });
    if (build.error || build.status !== 0) throw new Error("Не удалось собрать стенд. Проверьте установку .NET SDK 9.");
}

function fishKey() {
    if (process.env.FISH_AUDIO_API_KEY) return process.env.FISH_AUDIO_API_KEY;
    // In a separate worktree the presenter can explicitly point to their
    // existing configuration, without copying credentials into this tree.
    const pointer = join(root, ".local-run/voice-env-path");
    const path = existsSync(pointer) ? readFileSync(pointer, "utf8").trim() : join(root, ".env");
    return existsSync(path) ? parseEnv(readFileSync(path, "utf8")).FISH_AUDIO_API_KEY : undefined;
}

export function preview(port, { live = false, stdio = ["ignore", "pipe", "pipe"] } = {}) {
    const env = {
        PATH: process.env.PATH + delimiter + join(process.env.HOME, ".local/bin"),
        HOME: process.env.HOME,
        DOTNET_CLI_TELEMETRY_OPTOUT: "1",
        ...(live ? {
            CODEX_HOME: process.env.CODEX_HOME, CODEX_API_KEY: process.env.CODEX_API_KEY,
            FISH_AUDIO_API_KEY: fishKey(), DEMO_TRANSCRIPTION_KEY: process.env.DEMO_TRANSCRIPTION_KEY,
            HTTPS_PROXY: process.env.HTTPS_PROXY, NO_PROXY: process.env.NO_PROXY, SSL_CERT_FILE: process.env.SSL_CERT_FILE,
        } : { CODEX_HOME: join(root, ".local-run/test-codex-home") }),
    };
    return spawn(executable, [join(project, "bin/Release/net9.0/Sellevate.Demo.dll"), String(port)], {
        cwd: root, env, stdio,
    });
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
    const port = Number(process.env.SELLEVATE_DEMO_PORT || 4178);
    if (!Number.isInteger(port) || port < 1024 || port > 65535) throw new Error("Неверный порт стенда.");
    compile();
    const child = preview(port, { live: true, stdio: "inherit" });
    for (const signal of ["SIGINT", "SIGTERM", "SIGHUP"]) process.on(signal, () => child.kill(signal));
    child.on("exit", code => { process.exitCode = code ?? 1; });
}
