import { once } from "node:events";
import { createInterface } from "node:readline";
import { compile, preview } from "../../backend/demo-preview/server.mjs";

export async function setup(live = false) {
    compile();
    const child = preview(0, { live });
    child.stderr.on("data", data => process.stderr.write(data));
    const onExit = () => child.kill("SIGTERM");
    process.on("exit", onExit);
    async function close() {
        process.off("exit", onExit);
        if (child.exitCode === null && child.kill("SIGTERM")) await once(child, "exit");
    }
    const timer = setTimeout(onExit, 20_000);
    try {
        for await (const line of createInterface({ input: child.stdout })) {
            const match = /http:\/\/127\.0\.0\.1:\d+/.exec(line);
            if (match) return { url: match[0], close };
        }
        throw new Error("Стенд не запустился. Сначала выполните npm run demo:build в frontend.");
    } catch (error) {
        await close();
        throw error;
    } finally {
        clearTimeout(timer);
    }
}
