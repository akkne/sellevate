import assert from "node:assert/strict";
import { after, before, test } from "node:test";
import { mkdtempSync, mkdirSync, rmSync, writeFileSync } from "node:fs";
import { request } from "node:http";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { preview } from "../../backend/demo-preview/server.mjs";
import { isRecording, localVoice, maxBytes } from "../../backend/demo-preview/voice.mjs";

const root = mkdtempSync(join(tmpdir(), "demo-test-"));
let server;
let origin;
let inputs = 0;
const audio = Buffer.alloc(44 + 6400);
audio.write("RIFF", 0);
audio.writeUInt32LE(audio.length - 8, 4);
audio.write("WAVEfmt ", 8);
audio.writeUInt32LE(16, 16);
audio.writeUInt16LE(1, 20);
audio.writeUInt16LE(1, 22);
audio.writeUInt32LE(16_000, 24);
audio.writeUInt32LE(32_000, 28);
audio.writeUInt16LE(2, 32);
audio.writeUInt16LE(16, 34);
audio.write("data", 36);
audio.writeUInt32LE(audio.length - 44, 40);

before(async () => {
    for (const dir of ["assets", "audio", "skill-covers", "team", "stock-avatars"]) mkdirSync(join(root, dir));
    writeFileSync(join(root, "index.html"), "Синтетические данные");
    writeFileSync(join(root, ".env"), "never serve");
    writeFileSync(join(root, "assets", "bundle.js"), "demo()");
    server = preview(root, async input => {
        inputs++;
        assert.deepEqual(input, audio);
        return "Тест";
    });
    await new Promise(resolve => server.listen(0, "127.0.0.1", resolve));
    origin = `http://127.0.0.1:${server.address().port}`;
});

after(() => {
    server.close();
    rmSync(root, { recursive: true, force: true });
});

test("отдельная сборка не публикует конфигурацию, исходники и рабочий API", async () => {
    const response = await fetch(origin);
    assert.equal(response.status, 200);
    assert.equal(await response.text(), "Синтетические данные");
    assert.equal(response.headers.get("cache-control"), "no-store");
    assert.match(response.headers.get("content-security-policy"), /connect-src 'self'/);
    assert.equal(response.headers.get("set-cookie"), null);
    assert.equal((await fetch(origin + "/assets/bundle.js")).status, 200);
    for (const path of ["/.env", "/demo", "/../.env", "/%2e%2e%2F.env", "/api/logs", "/voice/../server.mjs"]) {
        assert.equal((await fetch(origin + path)).status, 404);
    }
    const wrongHost = await new Promise((resolve, reject) => {
        request(origin, { headers: { Host: "example.invalid" } }, response => {
            response.resume();
            resolve(response.statusCode);
        }).on("error", reject).end();
    });
    assert.equal(wrongHost, 403);
});

test("распознавание доступно только для одноимённого источника и корректного WAV", async () => {
    assert.equal(localVoice(root), null);
    assert.equal(isRecording(audio), true);
    assert.equal(isRecording(Buffer.alloc(maxBytes + 1)), false);
    assert.equal(isRecording(audio.subarray(0, 100)), false);
    const post = (headers, body = audio) => fetch(origin + "/voice", {
        method: "POST", headers: { origin, "X-Demo-Voice": "1", "Content-Type": "audio/wav", ...headers }, body,
    });
    assert.equal((await post({ origin: "https://example.invalid" })).status, 403);
    assert.equal((await post({ "X-Demo-Voice": "" })).status, 403);
    assert.equal((await post({ "Content-Type": "audio/mpeg" })).status, 415);
    assert.equal((await post({}, Buffer.alloc(50))).status, 400);
    assert.equal((await post({}, Buffer.alloc(maxBytes + 1))).status, 413);
    assert.equal(inputs, 0);
    assert.deepEqual(await (await post({})).json(), { text: "Тест" });
    assert.equal(inputs, 1);
});

test("без модели сервер сообщает о ручной расшифровке и не ставит запись в очередь", async () => {
    const local = preview(root, null);
    await new Promise(resolve => local.listen(0, "127.0.0.1", resolve));
    try {
        const address = `http://127.0.0.1:${local.address().port}`;
        const meta = await fetch(address + "/voice");
        assert.deepEqual(await meta.json(), { available: false });
        assert.equal(meta.headers.get("x-sellevate-demo"), "local");
        const response = await fetch(address + "/voice", {
            method: "POST", headers: { origin: address, "X-Demo-Voice": "1", "Content-Type": "audio/wav" }, body: audio,
        });
        assert.equal(response.status, 503);
        assert.equal(await response.text(), "");
    } finally { local.close(); }
});

test("одновременно обрабатывается одна запись, при сбое распознавания данные не раскрываются", async () => {
    let count = 0;
    const began = Promise.withResolvers();
    const pending = Promise.withResolvers();
    const local = preview(root, async () => {
        if (++count === 1) { began.resolve(); return pending.promise; }
        if (count === 2) throw new Error("Содержимое чужой записи");
        return "Тест";
    });
    await new Promise(resolve => local.listen(0, "127.0.0.1", resolve));
    try {
        const address = `http://127.0.0.1:${local.address().port}`;
        const send = () => fetch(address + "/voice", {
            method: "POST", headers: { origin: address, "X-Demo-Voice": "1", "Content-Type": "audio/wav" }, body: audio,
        });
        const first = send();
        await began.promise;
        assert.equal((await send()).status, 429);
        pending.resolve("Первая фраза");
        assert.deepEqual(await (await first).json(), { text: "Первая фраза" });
        const error = await send();
        assert.equal(error.status, 503);
        assert.equal(await error.text(), "");
        assert.deepEqual(await (await send()).json(), { text: "Тест" });
    } finally { pending.resolve(""); local.close(); }
});
