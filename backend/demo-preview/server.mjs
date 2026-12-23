import { createServer } from "node:http";
import { readFileSync, readdirSync } from "node:fs";
import { extname, join, resolve } from "node:path";
import { fileURLToPath } from "node:url";
import { isRecording, localVoice, maxBytes } from "./voice.mjs";

const types = {
    ".js": "text/javascript", ".css": "text/css", ".svg": "image/svg+xml",
    ".webp": "image/webp", ".png": "image/png", ".woff2": "font/woff2", ".wav": "audio/wav",
};
const policy = [
    "default-src 'none'", "script-src 'self'", "style-src 'self' 'unsafe-inline'",
    "img-src 'self' data:", "font-src 'self'", "media-src 'self' blob:", "connect-src 'self'",
    "form-action 'none'", "base-uri 'none'", "frame-ancestors 'none'",
].join("; ");

// Take a snapshot of the build. No path supplied by a browser reaches the filesystem.
function assets(root) {
    const index = readFileSync(join(root, "index.html"));
    const files = new Map([["/", ["text/html; charset=utf-8", index]]]);
    for (const dir of ["assets", "audio", "skill-covers", "team", "stock-avatars", ""]) {
        for (const file of readdirSync(join(root, dir), { withFileTypes: true })) {
            const type = types[extname(file.name)];
            if (!file.isFile() || !type || (!dir && file.name !== "logo.svg")) continue;
            const key = dir ? `/${dir}/${file.name}` : `/${file.name}`;
            files.set(key, [type, readFileSync(join(root, dir, file.name))]);
        }
    }
    return files;
}

export function preview(root, transcribe) {
    const files = assets(root);
    let busy = false;
    return createServer({ requestTimeout: 10_000 }, async (request, response) => {
        const host = `127.0.0.1:${request.socket.localPort}`;
        const { method, headers, url } = request;
        const end = (status, data = "", type = "text/plain; charset=utf-8") => {
            response.writeHead(status, {
                "Cache-Control": "no-store", "Content-Type": type, "Content-Security-Policy": policy,
                "Permissions-Policy": "microphone=(self), camera=(), geolocation=()",
                "X-Content-Type-Options": "nosniff", "Cross-Origin-Resource-Policy": "same-origin",
                "Referrer-Policy": "no-referrer", "X-Sellevate-Demo": "local",
            });
            response.end(data);
        };
        if (headers.host !== host || (headers.origin && headers.origin !== `http://${host}`)) return end(403);
        if (url === "/voice" && method === "GET") {
            return end(200, JSON.stringify({ available: !!transcribe }), "application/json");
        }
        if (url === "/voice" && method === "POST") {
            if (headers.origin !== `http://${host}` || headers["x-demo-voice"] !== "1") return end(403);
            if (!transcribe) return end(503);
            if (busy) return end(429);
            if (headers["content-type"] !== "audio/wav") return end(415);
            const size = Number(headers["content-length"]);
            if (!Number.isInteger(size) || size > maxBytes || size < 44) return end(413);
            const abort = new AbortController();
            response.on("close", () => abort.abort());
            busy = true;
            try {
                const chunks = [];
                for await (const chunk of request) chunks.push(chunk);
                const audio = Buffer.concat(chunks);
                if (!isRecording(audio)) return end(400);
                const text = await transcribe(audio, abort.signal);
                return end(200, JSON.stringify({ text }), "application/json");
            } catch {
                if (!response.destroyed) end(503);
            } finally {
                busy = false;
            }
            return;
        }
        const file = files.get(url);
        if (!file || (method !== "GET" && method !== "HEAD")) return end(404);
        end(200, file[1], file[0]);
    });
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
    const runtime = fileURLToPath(new URL("../../.local-run/", import.meta.url));
    const voice = localVoice(join(runtime, "voice"));
    const server = preview(join(runtime, "demo"), voice);
    server.listen(4178, "127.0.0.1", () => {
        console.log("Демоверсия Sellevate · http://127.0.0.1:4178");
        console.log(voice ? "Локальное распознавание включено." : "Доступны запись, самопроверка и текстовые ответы.");
    });
}
