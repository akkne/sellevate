// npm run demo:browser uses a fresh browser profile, no account and no provider.
// Pass -- --live only for an intentional test using the presenter's Codex and Fish.
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { join } from "node:path";
import { chromium } from "playwright-core";
import { root } from "../../backend/demo-preview/server.mjs";
import { setup } from "../../tests/backend/demo-server.mjs";

const live = process.argv.includes("--live");
const server = await setup(live);
const { url } = server;
const browser = await chromium.launch({
    channel: "chrome",
    args: ["--mute-audio", "--use-fake-device-for-media-stream", "--use-fake-ui-for-media-stream"],
}).catch(async error => { await server.close(); throw error; });
const errors = [];
const reference = JSON.parse(await readFile(join(root, ".local-run/reference.json"), "utf8"));

async function open(locale = "en-US", width = 1440, mockClock = false) {
    const page = await browser.newPage({ locale, viewport: { width, height: 900 }, reducedMotion: "reduce", hasTouch: width < 600 });
    page.setDefaultTimeout(12_000);
    page.on("pageerror", e => errors.push(e.message));
    page.on("console", m => {
        if (m.type() === "error" && !m.text().includes("status of 503")) errors.push(m.text().slice(0, 256));
    });
    page.on("request", r => {
        if (!r.url().startsWith(url + "/") && !r.url().startsWith("blob:" + url)) errors.push(r.url().slice(0, 128));
    });
    await page.addInitScript(() => {
        if (!sessionStorage.getItem("foreign")) {
            localStorage.setItem("foreign", "intact");
            sessionStorage.setItem("foreign", "intact");
        }
    });
    if (mockClock) await page.clock.install({ time: new Date("2026-12-23T09:00:00Z") });
    if (!live) await page.route("**/api/**", route => {
        if (route.request().method() === "GET") return route.continue();
        return route.fulfill({ status: 503, body: "" });
    });
    await page.goto(url);
    await page.getByRole("heading", { name: "Аналитика команды" }).waitFor();
    assert.equal(await page.locator("html").getAttribute("lang"), "ru");
    return page;
}

function controls(page) {
    const button = name => page.getByRole("button", { name, exact: typeof name === "string" }).first();
    const text = label => page.getByText(label, { exact: typeof label === "string" }).filter({ visible: true }).first().waitFor();
    const click = name => button(name).click();
    const nav = async name => {
        if (page.viewportSize().width < 1024) await click("Все разделы");
        await page.getByRole("navigation", { name: "Разделы" }).getByRole("button", { name, exact: true }).click();
    };
    const choose = async (control, name) => {
        await click(control);
        await page.getByRole("dialog").getByRole("button", { name }).first().click();
        await page.getByRole("dialog").waitFor({ state: "hidden" });
    };
    const role = name => choose(/Сменить роль/, name);
    const company = name => choose(/Сменить компанию/, name);
    const checkWidth = async () => {
        const overflow = await page.evaluate(() => document.documentElement.scrollWidth - innerWidth);
        assert.ok(overflow <= 0, `${await page.locator("h1").first().innerText()} выходит за экран на ${overflow}px`);
    };
    return { button, click, text, nav, role, company, checkWidth };
}

async function download(page, label) {
    const [file] = await Promise.all([page.waitForEvent("download"), controls(page).click(label)]);
    const content = await readFile(await file.path(), "utf8");
    assert.match(content, /синтетические данные/i);
    return content;
}

async function chart(page) {
    const plot = page.getByRole("slider", { name: /по датам/ });
    await plot.scrollIntoViewIfNeeded();
    const bounds = await plot.boundingBox();
    assert.ok(bounds.width > 140 && bounds.height > 100);
    const score = page.locator("[data-chart-score]");
    const average = await score.innerText();
    const observed = new Set();
    for (const fraction of [.001, .14, .26, .36, .44, .54, .62, .77, .92, .998]) {
        const x = bounds.x + fraction * bounds.width;
        const y = bounds.y + bounds.height * (fraction < .5 ? .96 : .03);
        if (page.viewportSize().width < 600) await page.touchscreen.tap(x, y);
        else await page.mouse.move(x, y);
        const percentage = await page.locator("[data-chart-tooltip] b").innerText();
        assert.equal(await score.innerText(), percentage);
        observed.add(percentage);
    }
    assert.ok(observed.size > 1, "От движения по всей ширине должно меняться крупное число");
    await plot.press("Home");
    assert.equal(await plot.getAttribute("aria-valuenow"), "1");
    await plot.press("ArrowRight");
    assert.equal(await plot.getAttribute("aria-valuenow"), "2");
    await plot.press("End");
    assert.equal(await plot.getAttribute("aria-valuenow"), await plot.getAttribute("aria-valuemax"));
    await plot.press("Escape");
    assert.equal(await score.innerText(), average);
    await page.mouse.move(0, 0);
}

async function analytics() {
    const page = await open();
    const { click, text, nav, role, company, button } = controls(page);
    await chart(page);
    for (const label of ["7 дней", "30 дней", "3 месяца"]) {
        await click(label);
        assert.equal(await button(label).getAttribute("aria-pressed"), "true");
        for (const [group, count] of [["0", 8], ["1", 8], ["2", 7], ["", 23]]) {
            await page.getByLabel("Группа продаж").selectOption(group);
            assert.equal(await page.locator(".heatmap tbody tr").count(), count);
            await click("Отчёт");
            const csv = await download(page, "Скачать CSV");
            assert.equal(csv.split("\r\n").length, count + 4);
            assert.equal(await page.locator(".report-sheet tbody tr").count(), count);
            await click("К аналитике");
        }
    }
    await page.getByLabel("Найти сотрудника").fill("нет такого имени");
    await text(/Такого сотрудника нет/);
    await nav("Моя команда");
    await page.getByLabel("Имя или должность").fill("нет такого имени");
    await text(/В команде нет совпадений/);
    await click("Sellevate, на главную");
    await text("Аналитика команды");
    await click("Экскурсия");
    for (let i = 1; i <= 7; i++) {
        await text(`${i} из 7`);
        if (i !== 7) await click("Далее");
    }
    await click("Назад");
    await page.keyboard.press("Escape");
    await text("Аналитика команды");
    await company(/Вельмарис/);
    await nav("Задания");
    await click("Новое задание");
    await page.getByLabel("Кому назначить").selectOption("homes-3");
    await page.getByRole("combobox", { name: "Материал" }).selectOption("2");
    await page.getByLabel("Минимальная оценка").selectOption("100");
    await click("Назначить");
    await page.reload();
    await page.locator("article").first().getByRole("button").first().click();
    await click(/Открыть задания, Ева Платонова/);
    await text("Мои задания");
    await text("Комиссия за подбор");
    await text("Для зачёта нужна оценка от 100%");
    await company(/Кворита/);
    assert.equal(await page.getByText("Комиссия за подбор", { exact: true }).count(), 0);
    await role(/Специалист по обучению/);
    await click("Результаты экзаменов");
    await text("Сдали из 23");
    await click("Sellevate, на главную");
    await text("Обучение by Sellevate");
    await page.close();
    console.log("Отчёты, 12 выборок, экскурсия, создание задания, смена компаний и ролей прошли.");
}

async function shortcuts() {
    const page = await open("en-US", 390);
    const { text, nav, button } = controls(page);
    const requests = [];
    page.on("request", r => { if (r.method() === "POST") requests.push(r.url()); });
    await page.goto(url + "/?company=homes&role=rep&page=tasks");
    await text("Мои задания");
    await button(/Сменить роль.*Ева Платонова/).waitFor();
    await button("Позвонить").waitFor();
    await button("Начать чат").waitFor();
    assert.equal(page.url(), url + "/");
    await nav("Мой прогресс");
    await page.reload();
    await page.getByRole("heading", { name: "Мой прогресс" }).waitFor();
    await page.goto(url + "/?company=software&role=coach&page=library");
    await text("Кворита Поток");
    await page.goto(url + "/?company=homes&role=rep&page=overview");
    await text("Кворита Поток");
    assert.deepEqual(requests, []);
    await page.close();
    console.log("Прямые ссылки открывают нужный профиль, без запуска звонка и перезаписи текущего экрана при обновлении.");
}

async function lifetime() {
    const page = await open("ru-RU", 1340, true);
    const { click, text, company, role, nav } = controls(page);
    await company(/Вельмарис/);
    await role(/Ева Платонова/);
    await click("Тёмная тема");
    await nav("База знаний");
    await click(/Шаблоны/);
    await page.locator(".kb-row").first().click();
    const field = page.locator(".form-row textarea").first();
    await field.fill("Ответ после десяти минут");
    await page.clock.fastForward(10 * 60000);
    await page.reload();
    await field.waitFor();
    assert.equal(await field.inputValue(), "Ответ после десяти минут");
    assert.equal(await page.locator("html").getAttribute("data-theme"), "dark");
    await page.goBack();
    await text("База знаний");
    await page.goForward();
    await field.waitFor();
    await page.clock.fastForward(16 * 60000);
    await page.mouse.move(22, 234);
    await page.mouse.move(119, 234);
    await page.clock.fastForward(10 * 60000);
    assert.equal(await field.inputValue(), "Ответ после десяти минут");
    await page.clock.fastForward(18 * 60000 + 6000);
    await click("Продолжить встречу");
    await page.clock.fastForward(29 * 60000);
    await text("Демо скоро начнётся заново");
    await page.clock.fastForward(66000);
    await text("Аналитика команды");
    assert.equal(await page.locator("html").getAttribute("data-theme"), null);
    await page.goBack();
    assert.equal((await page.locator("body").innerText()).includes("Ответ после десяти минут"), false);
    await page.reload();
    await text("Аналитика команды");
    await click("Настройки демо");
    await click("Начать новую встречу");
    await click("Отмена");
    await click("Настройки демо");
    await click("Начать новую встречу");
    await click("Начать заново");
    assert.deepEqual(await page.evaluate(() => [localStorage.getItem("foreign"), sessionStorage.getItem("foreign")]), ["intact", "intact"]);
    await page.close();
    console.log("Перезагрузка, навигация, 10 минут, активность, предупреждение и оба вида сброса прошли.");
}

async function learning() {
    const page = await open();
    const { click, nav, text, company, role } = controls(page);
    for (const data of reference) {
        await company(data.name);
        await role(/Сотрудник отдела продаж/);
        await nav("Обучение");
        for (let block = 0; block < 4; block++) {
            await click(`Блок ${block + 1}`);
            await page.getByText(data.lessons[block * 5].title, { exact: true }).first().click();
            await click("Перейти к тесту");
            await click(data.lessons[block * 5].cue);
            await click("К ответу клиенту");
            const input = page.getByRole("textbox", { name: "Ваш ответ" });
            await input.fill("Проверка черновика");
            await page.reload();
            await input.waitFor();
            assert.equal(await input.inputValue(), "Проверка черновика");
            await click("К программе");
            await click(new RegExp(`Экзамен · Блок ${block + 1}`));
            for (let n = 0; n < 5; n++) {
                await click(data.lessons[block * 5 + n].cue);
                await click(n === 4 ? "Сдать экзамен" : "Далее");
                if (n === 1) await page.reload();
            }
            await text("Экзамен сдан · 100%");
            await click("К программе");
        }
        await click("Итоговый экзамен");
        for (let n = 0; n < 5; n++) {
            await page.locator("fieldset button").first().click();
            await click(n === 4 ? "Сдать экзамен" : "Далее");
        }
        await text(/Верных ответов/);
        await nav("Разборы");
        assert.equal(await page.getByRole("button", { name: /Удачный разговор/ }).count(), 4);
        for (const title of [/Удачный разговор/, /Неудачный разговор/]) {
            await click(title);
            assert.equal(await page.locator(".review-columns ol").first().locator("li").count(), 6);
            await click("К разборам");
        }
    }
    await page.close();
    console.log("Все 12 блоков, 15 экзаменов, записи примеров и сохранение промежуточного шага прошли.");
}

async function knowledge() {
    const page = await open("en-US", 1366);
    const { click, nav, company, checkWidth } = controls(page);
    for (const data of reference) {
        await company(data.name);
        await nav("База знаний");
        const tabs = page.locator(".kb-filter button");
        for (let category = 0; category < 5; category++) {
            await tabs.nth(category).click();
            const rows = page.locator(".kb-row");
            const count = [5, 4, 8, 5, 3][category];
            assert.equal(await rows.count(), count);
            for (let index = 0; index < count; index++) {
                const expected = data.materials.find(entry => entry.key === `${category}-${index}`);
                await rows.nth(index).click();
                assert.equal(await page.locator("h1").innerText(), expected.title);
                await checkWidth();
                if (category === 0) {
                    const amount = page.locator(".quote-panel output b");
                    const initial = await amount.innerText();
                    const input = page.locator(".quote-panel input").first();
                    await input.fill("-3");
                    assert.equal(await amount.innerText(), "—");
                    assert.equal(await page.locator(".quote-panel button").isDisabled(), true);
                    await input.fill(await input.getAttribute("max"));
                    assert.notEqual(await amount.innerText(), initial);
                    assert.match(await download(page, /Скачать расчёт/), /Формула/);
                }
                if (category === 1 || category === 0) {
                    const first = page.locator(".kb-checks input").first();
                    await first.check();
                    assert.ok(await first.isChecked());
                }
                if (category === 2) {
                    const replies = new Set();
                    for (const button of await page.locator(".decision-tree [aria-pressed]").all()) {
                        await button.click();
                        replies.add(await page.locator(".active-branch blockquote").innerText());
                    }
                    assert.ok(replies.size >= 2);
                }
                if (category === 3) assert.ok(await page.locator(".kb-article .kb-reference").count() > 0);
                if (category === 4) {
                    const field = page.locator(".form-row textarea").first();
                    const marker = `Вымышленный пример ${data.name} ${index}`;
                    await field.fill(marker);
                    await page.reload();
                    assert.equal(await field.inputValue(), marker);
                    assert.ok((await download(page, "Скачать шаблон")).includes(marker));
                } else if (index === 0) assert.ok((await download(page, "Скачать материал")).includes(expected.title));
                await page.getByRole("main").getByRole("button").first().click();
                assert.equal(await rows.count(), count);
            }
        }
        const search = page.getByRole("searchbox");
        await search.fill("несуществующий материал 777");
        assert.equal(await page.locator(".kb-row").count(), 0);
        await search.fill(data.products[0][0]);
        await page.locator(".kb-row").first().click();
        assert.equal(await page.locator("h1").innerText(), data.products[0][0]);
        await click("К результатам поиска");
        assert.equal(await search.inputValue(), data.products[0][0]);
        await click("Очистить поиск");
        assert.equal(await page.locator(".kb-row").count(), 5);
    }
    await page.close();
    console.log("Открыты все 75 материалов, проверены 15 расчётов, 24 разветвлённых скрипта и 9 рабочих форм.");
}

async function layouts() {
    for (const width of [320, 390, 768, 1024, 1280, 1440, 1720]) {
        const page = await open(width === 390 ? "ru-RU" : "en-US", width);
        const { click, text, nav, company, role, checkWidth, button } = controls(page);
        await checkWidth();
        await company(/Вельмарис/);
        for (const title of ["Моя команда", "Задания", "Обучение", "База знаний", "Разборы"]) {
            await nav(title);
            await checkWidth();
        }
        await role(/Ева Платонова/);
        await text("Мой прогресс");
        assert.equal(await page.locator(".journal-row").count(), 4);
        await checkWidth();
        await chart(page);
        await click(/Вся история/);
        await click("Следующая страница");
        await click("Предыдущая страница");
        assert.ok(await button("Предыдущая страница").isDisabled());
        await page.keyboard.press("Escape");
        await page.getByRole("dialog").waitFor({ state: "hidden" });
        await nav("Задания");
        await checkWidth();
        await click("Позвонить");
        await page.locator(".call-stage").waitFor();
        await text("Повторить запрос");
        await checkWidth();
        await click("Повторить запрос");
        await text("Повторить запрос");
        assert.equal(await page.locator(".call-subtitles").count(), 0);
        if (width === 1440) {
            await click("Отменить звонок");
            await nav("Задания");
            await click("Позвонить");
            await text("Повторить запрос");
        }
        await click("В чат");
        await page.locator(".messenger").waitFor();
        assert.equal(await page.locator(".call-stage").count(), 0);
        await text("Повторить запрос");
        await checkWidth();
        const draft = page.getByRole("textbox", { name: "Ваш ответ" });
        const note = "Проверка сохранения при обрыве связи";
        if (width === 1440) {
            await draft.fill("Уточню время в пути до школы утром и расскажу, как договориться о закрытом показе без раскрытия точного адреса.");
            await page.setViewportSize({ width: 390, height: 844 });
            await page.waitForFunction(() => {
                const input = document.querySelector(".message-box textarea");
                return input.clientHeight > 70 && input.clientHeight >= input.scrollHeight;
            });
            await page.setViewportSize({ width, height: 900 });
        }
        await draft.fill(note);
        await page.reload();
        await text("Повторить запрос");
        assert.ok(await button("Отправить").isDisabled());
        assert.equal(await draft.inputValue(), note);
        await click("Позвонить");
        await text("Повторить запрос");
        await click("Текст");
        await click("Вернуться к черновику ответа");
        assert.equal(await draft.inputValue(), note);
        await click("К практике");
        await checkWidth();
        await nav("Задания");
        await click("Продолжить чат");
        await text("Повторить запрос");
        assert.equal(await draft.inputValue(), note);
        await click("Sellevate, на главную");
        await page.getByRole("heading", { name: "Мой прогресс" }).waitFor();
        await page.close();
        console.log(`${width} px. График, история, звонок, чат, обрыв связи и возврат по логотипу прошли.`);
    }
}

async function connected() {
    const page = await open("ru-RU");
    page.setDefaultTimeout(95_000);
    const { click, text, nav, company, role, button } = controls(page);
    const request = async (method, action) => {
        const [response] = await Promise.all([
            page.waitForResponse(r => r.url() === `${url}/api/${method}`),
            action(),
        ]);
        assert.equal(response.status(), 200, method);
        return response;
    };
    await company(/Вельмарис/);
    await role(/Ева Платонова/);
    await nav("Задания");
    const start = await request("dialog", () => click("Начать чат"));
    const first = await start.json();
    assert.ok(first.text.length > 10 && !first.ended);
    await page.locator(".dialog-log > p:not(.writing)").filter({ hasText: first.text }).waitFor();
    const audio = await request("speech", () => click("Позвонить"));
    assert.ok((await audio.body()).length > 4096);
    await text("Говорит Леонид");
    await click("В чат");
    const field = page.getByRole("textbox", { name: "Ваш ответ" });
    const answers = [
        "Леонид, какую часть маршрута нужно проверить? Есть ли у вас необычные требования, например, чтобы ребёнок мог добраться до школы на велосипеде?",
        "А если в дороге будет дождь, какой запасной вариант для вас удобен? На машине или пешком?",
        "До согласия владельца адрес останется закрытым. Я могу подготовить обезличенный план. Кому в семье его важно посмотреть?",
        "Согласую получателей с владельцем. Сегодня до 17 часов пришлю план без адреса и расчёт поездки к школе на восемь утра в этот чат. Подойдёт?",
    ];
    let count = 0;
    for (const reply of answers) {
        await field.fill(reply);
        if (count === 1) {
            await page.reload();
            assert.equal(await field.inputValue(), reply);
            await page.locator(".dialog-pair .outgoing").filter({ hasText: answers[0] }).waitFor();
        }
        const response = await request("dialog", () => click("Отправить"));
        const next = await response.json();
        await page.locator(".dialog-log > p:not(.writing)").filter({ hasText: next.text }).waitFor();
        assert.equal(await page.locator(".dialog-pair").count(), ++count);
        if (next.ended) break;
    }
    const result = await request("review", () => click(/Завершить$|Получить разбор/));
    assert.equal((await result.json()).criteria.length, 6);
    await page.locator(".review-head").waitFor();
    assert.equal(await page.locator(".review-transcript li [id^=answer]").count(), count);
    const score = await page.locator(".review-score").innerText();
    await click("Sellevate, на главную");
    await page.reload();
    assert.ok((await page.locator(".journal-row").first().innerText()).includes(score));
    await nav("База знаний");
    await click("Пример вопроса");
    await request("knowledge", () => click("Спросить"));
    await page.locator(".kb-answer .kb-reference").first().click();
    await page.locator(".kb-article").waitFor();
    await nav("Обучение");
    await click("Блок 1");
    const unit = reference.find(c => c.id === "homes").lessons[0];
    await page.getByText(unit.title, { exact: true }).first().click();
    await click("Перейти к тесту");
    await click(unit.cue);
    await click("К ответу клиенту");
    await field.fill("Если хотите убедиться в тишине, второй визит вечером позволит услышать улицу в час пик и сравнить с утренним показом.");
    assert.ok(await button("Проверить").isEnabled());
    await request("lesson", () => click("Проверить"));
    await text(/Вариант от Astra/);
    await page.close();
    console.log(`Astra и Fish Audio. Звонок, чат, ответов — ${count}, разбор, история, вопрос с источником и урок прошли.`);
}

try {
    const selection = process.argv.find(arg => arg.startsWith("--only="))?.slice(7).split(",");
    const checks = live ? [connected] : [analytics, shortcuts, lifetime, learning, knowledge, layouts];
    const chosen = selection ? checks.filter(check => selection.includes(check.name)) : checks;
    assert.ok(chosen.length);
    for (const check of chosen) await check();
    assert.deepEqual(errors, []);
} finally {
    await browser.close();
    await server.close();
}
