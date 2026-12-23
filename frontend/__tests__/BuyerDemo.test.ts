import { readFileSync } from "node:fs";
import { JSDOM } from "jsdom";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const demo = readFileSync("demos/buyer.html", "utf8");

describe("Локальная демонстрация переговоров", () => {
    let dom: JSDOM;
    let page: Document;

    beforeEach(() => {
        // Only execute the checked-in, self-contained application. External resources are disabled.
        dom = new JSDOM(demo, { runScripts: "dangerously" });
        dom.window.Element.prototype.scrollIntoView = vi.fn();
        page = dom.window.document;
    });
    afterEach(() => dom.window.close());

    function click(selector: string, index = 0) {
        page.querySelectorAll<HTMLElement>(selector)[index].click();
    }

    function change(selector: string, value: string, type = "input") {
        const input = page.querySelector<HTMLInputElement | HTMLSelectElement>(selector)!;
        input.value = value;
        input.dispatchEvent(new dom.window.Event(type));
    }

    it.each([
        [0, 0, "Проверка старой сделки", 7],
        [0, 1, "Пересмотр цены", 7],
        [1, 0, "После извинения", 6],
        [1, 1, "Отказ после давления", 2],
    ] as const)("проходит путь %i/%i, показывает разбор и предлагает новый бриф", (first, second, title, score) => {
        click(".choice", first);
        click(".choice", second);
        for (let i = 0; i < 5 && page.querySelector(".choice"); i++) click(".choice");
        click("#choices .primary");
        expect(page.querySelector("#result")?.textContent).toBe(title);
        expect(page.querySelector("#score")?.textContent).toBe(`${score} / 10`);
        expect(page.querySelectorAll("#metrics .metric")).toHaveLength(10);
        expect(page.querySelectorAll("#plan input")).toHaveLength(2);
        change("#range", "0");
        expect(page.querySelector("#stage")?.textContent).toBe("До разговора");
        click(".next-brief");
        expect(page.querySelectorAll("#library-cases article")).toHaveLength(1);
        click("#clear");
        expect(page.querySelectorAll("#library-cases article")).toHaveLength(100);
        click("#practice-tab");
        expect(page.querySelector("#review")?.hasAttribute("hidden")).toBe(false);
        click("#undo");
        expect(page.querySelector("#review")?.hasAttribute("hidden")).toBe(true);
    });

    it("открывает 25 пар, сопоставляет два варианта и оставляет выбор за читателем", () => {
        click("#library-tab");
        click("#portraits summary");
        const seen = new Set<string>();
        const choices = new Set<string>();
        for (let i = 0; i < 25; i++) {
            expect(page.getElementById("pair-number")?.textContent).toBe(`Пара ${i + 1} из 25`);
            expect(page.getElementById("pair-key")?.hasAttribute("hidden")).toBe(true);
            expect(page.querySelectorAll("#pair-cards article")).toHaveLength(0);
            const buttons = page.querySelectorAll("#pair-answers button");
            expect(buttons).toHaveLength(2);
            if (i === 0) click("#unsure");
            else click("#pair-answers button", i % 2);
            expect(page.activeElement?.id).toBe("pair-result");
            const cards = page.querySelectorAll("#pair-cards article");
            expect(cards).toHaveLength(2);
            for (const [index, card] of cards.entries()) {
                const title = card.querySelector("h3")!.textContent!;
                seen.add(title);
                const quotes = card.querySelectorAll("blockquote");
                expect(quotes).toHaveLength(2);
                expect(quotes[0].lastChild?.textContent).toBe(buttons[index].lastChild?.textContent);
                expect(!!quotes[1].lastChild?.textContent).toBe(true);
                if (card.classList.contains("target")) {
                    expect(title).toBe(page.getElementById("pair-title")?.textContent);
                    const message = page.getElementById("pair-result")!.textContent!;
                    expect(message).toContain(`В записи это ответ ${index + 1}`);
                    const verdict = i === 0 ? "" : index === i % 2 ? "Совпало. " : "Вы выбрали другой профиль. ";
                    expect(message.startsWith(verdict)).toBe(true);
                    choices.add(verdict);
                }
            }
            click("#pair-next");
            expect(page.activeElement?.id).toBe("pair-header");
        }
        expect(seen.size).toBe(50);
        expect(choices.size).toBe(3);
        expect(page.getElementById("pair-number")?.textContent).toBe("Пара 1 из 25");
        expect(page.getElementById("pair-back")?.hasAttribute("disabled")).toBe(true);
        click("#pair-next");
        click("#pair-back");
        expect(page.getElementById("pair-number")?.textContent).toBe("Пара 1 из 25");
    });

    it("показывает для каждого клиента только записанные тактики и обе рецензии", () => {
        click("#compare-tab");
        let pairs = 0;
        const people = page.querySelectorAll<HTMLOptionElement>("#person option");
        expect(people).toHaveLength(8);
        for (const person of people) {
            change("#person", person.value, "change");
            for (const style of page.querySelectorAll<HTMLOptionElement>("#style option")) {
                change("#style", style.value, "change");
                const versions = page.querySelectorAll("#versions article");
                expect(versions).toHaveLength(2);
                for (const version of versions) {
                    expect(version.querySelector(".client p")?.textContent).toBeTruthy();
                    expect(version.querySelectorAll(".judges p")).toHaveLength(2);
                }
                pairs++;
            }
        }
        expect(pairs).toBe(24);
    });

    it("сверяет расчёт минуты, меняет ставки и не показывает итог при неверном вводе", () => {
        click("#compare-tab");
        const values = () => [...page.querySelectorAll("#totals b")].map(node => node.textContent?.replace(/\s/g, ""));
        expect(values()).toEqual(["0,6957₽", "0,4340₽"]);
        change("#rate-in", "0");
        change("#rate-out", "0.0");
        change("#rate-stt", "0,9");
        expect(values()).toEqual(["1,1184₽", "1,1184₽"]);
        for (const bad of ["", "-1", "1.2.3", "нет"]) {
            change("#rate-tts", bad);
            expect(values()).toHaveLength(0);
            expect(page.querySelector("#rate-tts")?.getAttribute("aria-invalid")).toBe("true");
        }
        click("#restore-rates");
        expect(values()).toEqual(["0,6957₽", "0,4340₽"]);
    });
});
