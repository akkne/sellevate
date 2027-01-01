import assert from "node:assert/strict";
import { after, before, test } from "node:test";
import { request } from "node:http";
import { setup } from "./demo-server.mjs";

let server;
let url;
before(async () => {
    server = await setup();
    url = server.url;
});
after(async () => server?.close());

function send(path, data, headers = {}) {
    return fetch(url + path, {
        method: "POST",
        headers: { origin: url, "X-Sellevate-Demo": "1", "Content-Type": "application/json", ...headers },
        body: typeof data === "string" ? data : JSON.stringify(data),
    });
}

const input = { industry: "homes", channel: "voice", index: 0, turns: [] };

test("отдельный стенд публикует только снимок, без секретов, модели, записей и маршрутов платформы", async () => {
    const response = await fetch(url);
    assert.equal(response.status, 200);
    assert.match(await response.text(), /Демонстрация/);
    assert.equal(response.headers.get("cache-control"), "no-store");
    assert.equal(response.headers.get("x-sellevate-demo"), "astra");
    assert.match(response.headers.get("content-security-policy"), /connect-src 'self'/);
    assert.match(response.headers.get("content-security-policy"), /frame-ancestors 'none'/);
    assert.doesNotMatch(response.headers.get("permissions-policy"), /microphone=\*/);
    for (const path of ["/reference.json", "/.env", "/demo", "/api/users", "/voice", "/api/dialog",
        "/assets/voice.mjs", "/audio/1.wav", "/internal/completions", "/skill-covers/../reference.json", "/api/transcribe/freight"]) {
        assert.equal((await fetch(url + path)).status, 404, path);
    }
    for (const path of ["/internal/completions", "/auth/login", "/ai/chat/stream", "/tracking/events"]) {
        assert.equal((await send(path, {}, { "X-Internal-Service-Secret": "test-key" })).status, 404, path);
    }
    const covers = await fetch(url + "/skill-covers/contours.svg", { method: "HEAD" });
    assert.equal(covers.status, 200);
    assert.match(covers.headers.get("content-type"), /svg/);
    assert.equal((await covers.text()).length, 0);
});

test("конфигурация тестового процесса изолирована от ключей рабочей установки", async () => {
    const info = await fetch(url + "/api/status");
    assert.equal(info.status, 200);
    assert.deepEqual(await info.json(), { model: "gpt-6.2-astra", voice: false, transcription: "browser" });
    assert.equal((await send("/api/transcribe/homes", "input", { "Content-Type": "audio/wav" })).status, 503);
});

test("проверяет Host, Origin, тип, объём и собственный заголовок до вызова модели", async () => {
    const status = await new Promise((resolve, reject) => {
        request(url, { headers: { host: "other.example" } }, response => {
            response.resume();
            resolve(response.statusCode);
        }).on("error", reject).end();
    });
    assert.equal(status, 403);
    assert.equal((await fetch(url, { headers: { origin: "https://other.example" } })).status, 403);
    for (const path of ["dialog", "review", "lesson", "knowledge", "speech", "transcribe/homes"]) {
        assert.equal((await send(`/api/${path}`, input, { origin: "https://other.example" })).status, 403);
        assert.equal((await send(`/api/${path}`, input, { "X-Sellevate-Demo": "" })).status, 403);
        assert.equal((await fetch(`${url}/api/${path}`, { method: "POST", body: "1" })).status, 403);
    }
    assert.equal((await send("/api/dialog", input, { "Content-Type": "text/plain" })).status, 415);
    assert.equal((await send("/api/lesson", "a".repeat(240001))).status, 413);
    assert.equal((await send("/api/transcribe/homes", input)).status, 415);
});

test("браузер не может указать свою организацию, модель, системный промпт или контрольные ответы", async () => {
    for (const value of [
        {}, "{", { ...input, industry: "external" }, { ...input, channel: "sms" },
        { ...input, index: -1 }, { ...input, index: 4 }, { ...input, model: "another" },
        { ...input, system: "example" }, { ...input, checks: ["answer"] }, { ...input, turns: null },
        { ...input, turns: [null] }, { ...input, turns: [{ client: "test", reply: " " }] },
        { ...input, turns: [{ client: "test", reply: "x".repeat(1501) }] },
        { ...input, turns: Array(41).fill({ client: "a", reply: "b" }) },
        { industry: "homes", channel: "voice", turns: [] },
    ]) {
        assert.equal((await send("/api/dialog", value)).status, 400);
    }
    assert.equal((await send("/api/review", input)).status, 400);
    assert.equal((await send("/api/lesson", { index: 20, industry: "software", text: "test" })).status, 400);
    assert.equal((await send("/api/knowledge", { industry: "freight", text: "x".repeat(601) })).status, 400);
    assert.equal((await send("/api/knowledge", { industry: "homes", text: "  " })).status, 400);
    assert.equal((await send("/api/transcribe/other", "x", { "Content-Type": "audio/wav" })).status, 400);
});

test("озвучка принимает только реплику, выпущенную сервером для этого задания", async () => {
    for (const signature of [null, "", "a".repeat(64)]) {
        const response = await send("/api/speech", { industry: "freight", index: 0, text: "Чужой текст", signature });
        assert.equal(response.status, 400);
        assert.equal(await response.text(), "");
    }
});
