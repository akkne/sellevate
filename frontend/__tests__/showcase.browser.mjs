// Uses a temporary Chrome profile and a loopback port independent of the presenter's session.
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { fileURLToPath } from "node:url";
import { chromium } from "playwright-core";
import { preview } from "../../backend/demo-preview/server.mjs";
import { localVoice } from "../../backend/demo-preview/voice.mjs";

const runtime = path => fileURLToPath(new URL("../../.local-run/" + path, import.meta.url));
const voice = process.argv.includes("--audio");
const narrated = process.argv.includes("--narration");
const server = preview(runtime("demo"), voice ? localVoice(runtime("voice")) : null);
const browser = await chromium.launch({
    channel: "chrome",
    args: ["--mute-audio", "--use-fake-device-for-media-stream", "--use-fake-ui-for-media-stream",
        ...(voice ? [`--use-file-for-fake-audio-capture=${runtime("check.wav")}`] : [])],
});
await new Promise(resolve => server.listen(0, "127.0.0.1", resolve));
const url = `http://127.0.0.1:${server.address().port}`;
const errors = [];

async function open(locale, width) {
    const page = await browser.newPage({ locale, viewport: { width, height: 900 }, reducedMotion: "reduce" });
    page.setDefaultTimeout(12_000);
    page.on("pageerror", e => errors.push(e.message));
    page.on("console", m => { if (m.type() === "error") errors.push(m.text().slice(0, 256)); });
    page.on("request", r => {
        if (!r.url().startsWith(url + "/") && !r.url().startsWith("blob:" + url)) errors.push(r.url().slice(0, 128));
    });
    await page.addInitScript(() => {
        localStorage.setItem("foreign", "intact");
        sessionStorage.setItem("foreign", "intact");
    });
    await page.goto(url);
    await page.getByRole("heading", { name: "Аналитика команды" }).waitFor();
    assert.equal(await page.locator("html").getAttribute("lang"), "ru");
    return page;
}

function controls(page) {
    const button = name => page.getByRole("button", { name, exact: typeof name === "string" });
    const text = label => page.getByText(label, { exact: typeof label === "string" }).first().waitFor();
    const click = async name => button(name).first().click();
    const nav = async name => {
        if (page.viewportSize().width < 1024) await click("Все разделы");
        await page.getByRole("navigation", { name: "Разделы" }).getByRole("button", { name, exact: true }).click();
    };
    const choose = async (control, name) => {
        await click(control);
        await page.getByRole("dialog").getByRole("button", { name }).click();
        await page.getByRole("dialog").waitFor({ state: "hidden" });
    };
    const role = name => choose(/Сменить роль/, name);
    const company = name => choose(/Сменить компанию/, name);
    const checkWidth = async () => assert.equal(await page.evaluate(() => document.body.scrollWidth <= innerWidth), true);
    return { button, click, text, nav, role, company, checkWidth };
}

async function play(page, positive) {
    const { click, text } = controls(page);
    for (let n = 0; n < 3; n++) {
        const input = page.getByRole("textbox", { name: "Ваш ответ" });
        await input.waitFor();
        if (positive) await click("Взять пример");
        else await input.fill("Я пока не знаю.");
        await click(n === 2 ? "Завершить" : "Ответить");
    }
    await text(positive ? "Тренировка пройдена" : "Стоит повторить");
    await text(positive ? /Выполнено критериев — 6 из 6/ : /Выполнено критериев — 0 из 6/);
}

async function flow() {
    const page = await open("en-US", 1440);
    const { button, text, click, nav, company, role } = controls(page);
    const calls = () => page.getByText("Тренировок", { exact: true }).locator("..").locator("dd").innerText().then(Number);
    const initial = await calls();
    assert.equal(await page.locator("tbody tr").count(), 23);
    await click("7 дней");
    assert.ok(await calls() < initial);
    await page.getByLabel("Группа продаж").selectOption("1");
    assert.equal(await page.locator("tbody tr").count(), 8);
    await click("Отчёт");
    const downloaded = page.waitForEvent("download");
    await click("Скачать CSV");
    const file = await downloaded;
    const table = await readFile(await file.path(), "utf8");
    assert.match(table, /Синтетические данные/);
    assert.match(table, /Срочные поставки/);
    assert.equal(table.split("\r\n").length, 12);
    await file.delete();
    await click("К аналитике");
    assert.equal(await page.locator("tbody tr").count(), 8);
    await page.getByLabel("Группа продаж").selectOption("");
    await page.getByRole("searchbox").fill("Левина");
    await click(/Анна Левина/);
    await text("История обучения");
    await click("Назначить задание");
    await page.getByLabel("Материал").selectOption("2");
    await click("Назначить");
    await button(/Поезд или сборный контейнер/).first().click();
    await click(/Открыть задания, Анна Левина/);
    assert.equal(await button("Аналитика").count(), 0);
    await click("Начать");
    await play(page, false);
    await click("Мои задания");
    await text(/Повторить · до/);
    await click("Пройти ещё раз");
    await play(page, true);
    await click("Мои задания");
    await text(/Выполнено · до/);
    await role(/Руководитель отдела продаж/);
    assert.equal(await calls(), initial + 2);
    await nav("Задания");
    await text("Выполнено 1 из 1");
    await nav("Разборы");
    await text("Эта встреча · 2");
    await company(/Вельмарис/);
    await nav("Разборы");
    await text("Эта встреча · 0");
    await nav("База знаний");
    await page.getByRole("searchbox").fill("неизвестный материал");
    await text(/Ничего не найдено/);
    await page.getByRole("searchbox").fill("Адрес закрытого");
    await click(/Адрес закрытого показа/);
    await click("Тренироваться");
    await play(page, true);
    await company(/Кворита/);
    await role(/Специалист по обучению/);
    await text("Обучение by Sellevate");
    await click("Результаты экзаменов");
    await text("Сдали из 23");
    await page.getByLabel("Показать только тех, кому нужна пересдача").check();
    await click("К программе");
    await click("Блок 1");
    await click(/Когда преимущество/);
    await click("Перейти к тесту");
    await click("Связать свойство с задачей клиента");
    await click("К ответу клиенту");
    await page.getByRole("textbox", { name: "Ваш ответ" }).fill("Сразу увидите причину возврата, сэкономите время на поиске писем.");
    await click("Проверить");
    await text("Урок завершён · 100%");
    await click("К программе");
    await click("Итоговый экзамен");
    const correct = ["720 000 ₽", "«Контроль»", "Один маршрут, до 20 участников", "30 обезличенных заявок на стенде", "До старта с владельцем процесса"];
    for (const [i, choice] of correct.entries()) {
        await click(choice);
        await click(i < 4 ? "Далее" : "Сдать экзамен");
    }
    await text("Экзамен сдан · 100%");
    await click("Ещё попытка");
    await click("60 000 ₽");
    await click("Далее");
    await click("Назад");
    assert.equal(await button("60 000 ₽").getAttribute("aria-pressed"), "true");
    await company(/Фарвато/);
    await role(/Руководитель отдела продаж/);
    assert.equal(await calls(), initial + 2);
    await click("Сбросить демо");
    await click("Отмена");
    assert.equal(await calls(), initial + 2);
    await click("Сбросить демо");
    await click("Сбросить всё");
    assert.equal(await calls(), initial);
    await nav("Разборы");
    await text("Эта встреча · 0");
    await click("Экскурсия");
    await click("Далее");
    await click("Назад");
    for (let i = 1; i < 7; i++) await click("Далее");
    await click("Пройти тренировку");
    await play(page, true);
    await click("Мои задания");
    await text(/Выполнено · до/);
    await page.reload();
    await text("Аналитика команды");
    assert.equal(await calls(), initial);
    assert.deepEqual(await page.evaluate(() => [Object.entries(localStorage), Object.entries(sessionStorage)]),
        [[["foreign", "intact"]], [["foreign", "intact"]]]);
    await page.close();
    console.log("Пройдены назначения, изоляция, разбор, тест, экзамен, отчёт, экскурсия и сброс.");
}

async function mobile() {
    const page = await open("ru-RU", 390);
    const { nav, click, role, text, company, checkWidth } = controls(page);
    await checkWidth();
    await click("Все разделы");
    await click("Тёмная тема");
    await page.keyboard.press("Escape");
    assert.equal(await page.locator("html").getAttribute("data-theme"), "dark");
    await role(/Сотрудник отдела продаж/);
    for (const name of [/Фарвато/, /Кворита/, /Вельмарис/]) {
        await company(name);
        await nav("Практика");
        await checkWidth();
        await click("Начать чат");
        await checkWidth();
        await play(page, true);
        await click("К сценариям");
        await text("Начать чат");
        await nav("База знаний");
        await click("Скрипты продаж");
        await checkWidth();
        await nav("Обучение");
        await click("Блок 4");
        await checkWidth();
    }
    await page.close();
    console.log("На телефоне пройдены три компании, тёмная тема и смена роли.");
}

async function timeout() {
    const page = await open("en-US", 1280);
    await page.clock.install();
    await page.reload();
    const { company, text, click } = controls(page);
    await company(/Кворита/);
    await page.clock.fastForward(29 * 60_000 + 5_000);
    await text("Демо скоро начнётся заново");
    await click("Продолжить встречу");
    await page.clock.fastForward(31 * 60_000);
    await text("Фарвато");
    await text("Аналитика команды");
    await page.close();
    console.log("Автосброс проверен с управляемыми часами.");
}

async function keyboardAndFallback() {
    const page = await open("en-US", 1366);
    const { nav, click, button, role, text } = controls(page);
    const roleControl = button(/Сменить роль/);
    await roleControl.focus();
    await page.keyboard.press("Enter");
    await click("Выбрать другого сотрудника");
    await page.getByRole("dialog").getByRole("searchbox").fill("Юдина");
    await click(/Ася Юдина/);
    await text("Мой прогресс");
    assert.match(await roleControl.getAttribute("aria-label"), /Ася Юдина/);
    assert.equal(await button("Моя команда").count(), 0);
    await click("Экскурсия");
    await text("Аналитика команды");
    await page.keyboard.press("Escape");
    await text("Мой прогресс");
    await page.evaluate(() => {
        navigator.mediaDevices.getUserMedia = () => Promise.reject(new DOMException("Test", "NotAllowedError"));
    });
    await nav("Практика");
    await click("Начать чат");
    assert.ok(await button("Ответить").isDisabled());
    await click("Ответить голосом");
    await text(/Нет доступа к микрофону/);
    await play(page, true);
    await role(/Сотрудник отдела продаж/);
    await nav("Разборы");
    await text("Эта встреча · 1");
    await click(/Сменить роль/);
    await click("Выбрать другого сотрудника");
    await click(/Анна Левина/);
    await nav("Разборы");
    await text("Эта встреча · 0");
    await page.close();
    console.log("Проверены клавиатура, отказ микрофона и видимость личных разговоров.");
}

async function assignedExam() {
    const page = await open("ru-RU", 1366);
    const { nav, role, company, text, click, button } = controls(page);
    await company(/Кворита/);
    await role(/Специалист по обучению/);
    await nav("Задания");
    await click("Новое задание");
    await click("Экзамен");
    await page.getByLabel("Материал").selectOption("4");
    await page.getByLabel("Кому назначить").selectOption("group-0");
    await page.getByLabel("Минимальная оценка").selectOption("100");
    await text(/Получателей — 8/);
    await click("Назначить");
    await click(/Итоговый экзамен/);
    await click(/Открыть задания, Матвей Акимов/);
    const card = page.getByRole("article").filter({ hasText: "Итоговый экзамен" });
    await card.getByRole("button", { name: "Начать" }).click();
    assert.ok(await button("Далее").isDisabled());
    const wrong = ["60 000 ₽", "«Поток»", "Все процессы заказчика", "Копия рабочей базы", "На четырнадцатый день"];
    const correct = ["720 000 ₽", "«Контроль»", "Один маршрут, до 20 участников", "30 обезличенных заявок на стенде", "До старта с владельцем процесса"];
    for (const choices of [wrong, correct]) {
        for (const [i, choice] of choices.entries()) {
            await click(choice);
            await click(i < 4 ? "Далее" : "Сдать экзамен");
        }
        await text(choices === wrong ? "Пока ниже порога · 0%" : "Экзамен сдан · 100%");
        await click("Мои задания");
        assert.match(await card.innerText(), choices === wrong ? /Повторить · до/ : /Выполнено · до/);
        if (choices === wrong) await card.getByRole("button", { name: "Пройти ещё раз" }).click();
    }
    await role(/Специалист по обучению/);
    await nav("Задания");
    await text("Выполнено 1 из 8");
    await page.close();
    console.log("Проверены групповое назначение экзамена, ошибка, пересдача и отчёт методиста.");
}

async function microphone() {
    const page = await open("en-US", 1366);
    const { nav, click, text } = controls(page);
    await nav("Практика");
    const speech = narrated ? page.waitForResponse(r => r.url().includes("/audio/line-") && r.ok()) : null;
    await click("Позвонить");
    if (speech) {
        const response = await speech;
        assert.match(response.headers()["content-type"], /audio\/wav/);
        await text("Остановить");
    }
    await click("Ответить голосом");
    await text(/Идёт запись/);
    await page.waitForTimeout(voice ? 5100 : 800);
    await click(/Остановить ·/);
    if (voice) {
        const editor = page.getByRole("textbox", { name: "Ваш ответ" });
        await page.getByText(/Проверьте расшифровку/).waitFor({ timeout: 30_000 });
        assert.match(await editor.inputValue(), /поставк|сравниваете/i);
    } else await text(/нет модели распознавания/);
    await click("Моя запись");
    await page.getByRole("textbox", { name: "Ваш ответ" }).fill("С какой ценой сравниваете доставку до склада?");
    await click("Ответить");
    await text(/Действительно, там только до терминала/);
    await page.close();
    console.log(voice ? "Успешна локальная расшифровка синтетического WAV." : "Проверен голосовой ответ без модели распознавания.");
}

try {
    await flow();
    await mobile();
    await timeout();
    await keyboardAndFallback();
    await assignedExam();
    await microphone();
    assert.deepEqual(errors, []);
    console.log("Внешних запросов и ошибок браузера нет.");
} finally {
    await browser.close();
    server.close();
}
