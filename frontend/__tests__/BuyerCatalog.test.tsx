import { afterEach, describe, expect, it, vi } from "vitest";
import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { BuyerCatalog } from "@/features/dialog/components/buyer-catalog";
import type { BuyerLibrary } from "@/features/dialog/hooks/use-dialog";
import { apiClient } from "@/shared/api/api-client";

const push = vi.fn();
let query = "";
vi.mock("next/navigation", () => ({
    useRouter: () => ({ push }),
    useSearchParams: () => new URLSearchParams(query),
}));

const catalog: BuyerLibrary = {
    bundleId: "practice", modeId: "custom", voiceEnabled: true,
    scenarios: [
        { id: "data", title: "Перенос данных", industry: "Технологии", brief: "Клиент меняет CRM.", goal: "Проверьте перенос." },
        { id: "setup", title: "Настройка касс", industry: "Технологии", brief: "Открывается сеть.", goal: "Обсудите выезд." },
        { id: "bakery", title: "Хлеб к открытию", industry: "Доставка", brief: "Елена ищет надёжного поставщика.", goal: "Уточните время доставки." },
        { id: "fish", title: "Рыба для ресторана", industry: "Доставка", brief: "Антон выбирает товар.", goal: "Согласуйте график." },
    ],
    personas: [
        { id: "exit", title: "Берёт паузу", focus: "Риски", description: "Хочет иметь возможность отказаться.",
            examples: ["А если передумаю?", "Вы вернёте деньги?"], scenarioIds: ["data", "bakery"] },
        { id: "total", title: "Считает расходы", focus: "Деньги", description: "Проверяет договор.",
            examples: ["Сколько стоит доставка?", "А если заберу сам?"], scenarioIds: ["setup", "fish"] },
    ],
};

function wideScreen() {
    const media = window.matchMedia("");
    vi.spyOn(window, "matchMedia").mockImplementation(query => ({ ...media, matches: true, media: query }));
}

function setup(data: BuyerLibrary | null = catalog, url = "", cache = new QueryClient({
    defaultOptions: { queries: { retry: false, staleTime: Infinity } },
})) {
    query = url;
    cache.setQueryData(["voice", "config"], { enabled: true });
    if (data) cache.setQueryData(["dialog", "buyer-scenarios"], data);
    vi.stubGlobal("SpeechRecognition", class {});
    const view = () => <QueryClientProvider client={cache}><BuyerCatalog /></QueryClientProvider>;
    const { rerender } = render(view());
    return (next: string) => { query = next; rerender(view()); };
}

afterEach(() => {
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
    push.mockReset();
});

describe("Каталог клиентов и ситуаций", () => {
    it.each(["en-US", "ru-RU"])("показывает публичные карточки, ищет по обоим примерам речи и сохраняет фильтры вкладок (%s)", locale => {
        vi.spyOn(navigator, "language", "get").mockReturnValue(locale);
        const post = vi.spyOn(apiClient, "post");
        const go = setup();
        expect(screen.getByRole("link", { name: "Психотипы 2" })).toHaveAttribute("aria-current", "page");
        expect(screen.getByRole("link", { name: "Сценарии 4" })).toHaveAttribute("href", "/dialog/library?view=scenarios");
        const person = within(screen.getByRole("article", { name: "Берёт паузу" }));
        expect(person.getByText("«А если передумаю?»")).toBeVisible();
        const example = person.getByRole("button", { name: /Другая реплика/ });
        fireEvent.click(example);
        expect(person.getByText("«Вы вернёте деньги?»")).toBeVisible();
        fireEvent.click(example);
        expect(person.getByText("«А если передумаю?»")).toBeVisible();
        fireEvent.click(example);
        fireEvent.change(screen.getByLabelText("Поиск по психотипам"), { target: { value: "ПЕРЕДУМАЮ" } });
        expect(person.getByText("«А если передумаю?»")).toBeVisible();
        fireEvent.change(screen.getByLabelText("Поиск по психотипам"), { target: { value: " ВЕРНЕТЕ  паузу" } });
        expect(screen.getByRole("status")).toHaveTextContent("Найдено 1 из 2");
        expect(screen.getByText("«Вы вернёте деньги?»")).toBeVisible();
        fireEvent.change(screen.getByLabelText("Мотив клиента"), { target: { value: "Деньги" } });
        expect(screen.getByText("Ничего не нашли")).toBeVisible();
        go("view=scenarios");
        expect(screen.getAllByRole("article")).toHaveLength(4);
        fireEvent.change(screen.getByLabelText("Отрасль"), { target: { value: "Доставка" } });
        fireEvent.change(screen.getByLabelText("Поиск по сценариям"), { target: { value: "время надежного" } });
        expect(screen.getByRole("article", { name: "Хлеб к открытию" })).toBeVisible();
        expect(screen.getByRole("status")).toHaveTextContent("Найдено 1 из 4");
        go("");
        expect(screen.getByLabelText("Мотив клиента")).toHaveValue("Деньги");
        fireEvent.click(screen.getByRole("button", { name: "Сбросить фильтры" }));
        expect(screen.getAllByRole("article")).toHaveLength(2);
        go("view=scenarios");
        expect(screen.getAllByRole("article")).toHaveLength(1);
        expect(post).not.toHaveBeenCalled();
    });

    it("на большом экране выбирает клиента стрелками и сохраняет выбор обеих вкладок", async () => {
        wideScreen();
        const user = userEvent.setup();
        const go = setup();
        expect(screen.getAllByRole("article")).toHaveLength(1);
        const first = screen.getByRole("radio", { name: /Берёт паузу/ });
        expect(first).toBeChecked();
        first.focus();
        await user.keyboard("{ArrowDown}");
        expect(screen.getByRole("radio", { name: /Считает расходы/ })).toBeChecked();
        const person = within(screen.getByRole("article", { name: "Считает расходы" }));
        expect(person.getByText("«Сколько стоит доставка?»")).toBeVisible();
        const configure = person.getByRole("button", { name: "Рыба для ресторана" });
        await user.click(configure);
        const dialog = within(screen.getByRole("dialog", { name: "Настройка разговора" }));
        expect(dialog.getByLabelText("Психотип клиента")).toHaveValue("total");
        expect(dialog.getByLabelText("Ситуация")).toHaveValue("fish");
        await user.keyboard("{Escape}");
        expect(configure).toHaveFocus();
        go("view=scenarios");
        await user.click(screen.getByRole("radio", { name: /Хлеб к открытию/ }));
        expect(screen.getByText("Уточните время доставки.")).toBeVisible();
        go("");
        expect(screen.getByRole("article", { name: "Считает расходы" })).toBeVisible();
        go("view=scenarios");
        expect(screen.getByRole("radio", { name: /Хлеб к открытию/ })).toBeChecked();
        await user.click(screen.getByRole("button", { name: /Настроить разговор/ }));
        expect(screen.getByLabelText("Ситуация")).toHaveValue("bakery");
        expect(screen.getByLabelText("Психотип клиента")).toHaveDisplayValue("По сценарию · Берёт паузу");
    });

    it("показывает найденную реплику, пустую выдачу и возвращает фокус при очистке", async () => {
        wideScreen();
        const user = userEvent.setup();
        setup();
        const search = screen.getByRole("searchbox", { name: "Поиск по психотипам" });
        await user.type(search, "Заберу");
        expect(screen.getByText("«А если заберу сам?»")).toBeVisible();
        expect(screen.getByRole("status")).toHaveTextContent("Найдено 1 из 2");
        await user.selectOptions(screen.getByLabelText("Мотив клиента"), "Риски");
        expect(screen.queryAllByRole("radio")).toHaveLength(0);
        expect(screen.getByText("Ничего не нашли")).toBeVisible();
        await user.click(screen.getByRole("button", { name: "Очистить поиск" }));
        expect(search).toHaveFocus();
        expect(screen.getByLabelText("Мотив клиента")).toHaveValue("Риски");
        expect(screen.getByRole("article", { name: "Берёт паузу" })).toBeVisible();
        await user.click(screen.getByRole("button", { name: "Сбросить фильтры" }));
        expect(search).toHaveFocus();
        expect(screen.getAllByRole("radio")).toHaveLength(2);
    });

    it("синхронизирует страницу сетки с выбором в списке и начинает поиск с первой страницы", async () => {
        wideScreen();
        const user = userEvent.setup();
        const scenarios = Array.from({ length: 25 }, (_, index) => ({
            ...catalog.scenarios[0], id: String(index), title: `Заказ №${index + 1}`,
        }));
        setup({ ...catalog, scenarios }, "view=scenarios");
        const list = screen.getByRole("button", { name: "Список с подробностями" });
        const grid = screen.getByRole("button", { name: "Сетка карточек" });
        expect(list).toHaveAttribute("aria-pressed", "true");
        await user.click(screen.getByRole("radio", { name: /Заказ №19/ }));
        await user.click(grid);
        expect(grid).toHaveAttribute("aria-pressed", "true");
        expect(screen.getByText("13–24 из 25")).toBeVisible();
        expect(screen.getByRole("article", { name: "Заказ №19" })).toBeVisible();
        await user.click(list);
        expect(screen.getByRole("radio", { name: /Заказ №19/ })).toBeChecked();
        await user.click(grid);
        await user.click(screen.getByRole("button", { name: "Следующая страница" }));
        expect(screen.getByRole("heading", { name: "Библиотека переговоров" })).toHaveFocus();
        expect(screen.getByRole("article", { name: "Заказ №25" })).toBeVisible();
        expect(screen.getByRole("button", { name: "Следующая страница" })).toBeDisabled();
        await user.click(list);
        expect(screen.getByRole("radio", { name: /Заказ №25/ })).toBeChecked();
        await user.click(grid);
        await user.type(screen.getByLabelText("Поиск по сценариям"), "заказ");
        expect(screen.getByText("1–12 из 25")).toBeVisible();
        expect(screen.getByRole("button", { name: "Предыдущая страница" })).toBeDisabled();
        expect(screen.getAllByRole("article")).toHaveLength(12);
    });

    it("отличает пустой ответ от ошибки и позволяет обновить список", async () => {
        const get = vi.spyOn(apiClient, "get").mockResolvedValue(catalog);
        setup({ ...catalog, scenarios: [], personas: [] });
        expect(screen.getByRole("status")).toHaveTextContent("В этом разделе пока нет карточек");
        expect(screen.queryByRole("alert")).toBeNull();
        fireEvent.click(screen.getByRole("button", { name: "Обновить" }));
        expect(await screen.findAllByRole("article")).toHaveLength(2);
        expect(get).toHaveBeenCalledOnce();
    });

    it("оставляет доступными сохранённые карточки при сбое фонового запроса", async () => {
        const get = vi.spyOn(apiClient, "get").mockRejectedValueOnce(new Error("offline")).mockResolvedValue(catalog);
        const cache = new QueryClient({ defaultOptions: { queries: { retry: false } } });
        setup(catalog, "", cache);
        expect(await screen.findByRole("alert")).toHaveTextContent("Показаны сохранённые данные");
        expect(screen.getAllByRole("article")).toHaveLength(2);
        fireEvent.click(screen.getByRole("button", { name: "Повторить" }));
        await waitFor(() => expect(screen.queryByRole("alert")).toBeNull());
        expect(get).toHaveBeenCalledTimes(2);
    });

    it.each(["chat", "voice"])("оставляет выбранный психотип при смене ситуации и отправляет только ключи (%s)", async channel => {
        const post = vi.spyOn(apiClient, "post").mockResolvedValue({ id: "train 1" });
        setup();
        fireEvent.click(screen.getByRole("button", { name: "Хлеб к открытию" }));
        const modal = within(screen.getByRole("dialog"));
        expect(modal.getByLabelText("Психотип клиента")).toHaveValue("exit");
        expect(modal.getByRole("heading", { name: "Хлеб к открытию" })).toBeVisible();
        expect(modal.getAllByRole("radio")[0]).toBeChecked();
        fireEvent.change(modal.getByLabelText("Ситуация"), { target: { value: "fish" } });
        expect(modal.getByLabelText("Психотип клиента")).toHaveValue("exit");
        expect(modal.getByText("Согласуйте график.")).toBeVisible();
        fireEvent.change(modal.getByLabelText("Сложность"), { target: { value: "expert" } });
        expect(post).not.toHaveBeenCalled();
        fireEvent.click(modal.getByRole("button", { name: channel === "voice" ? "Позвонить" : "Начать чат" }));
        expect(modal.getByLabelText("Психотип клиента")).toBeDisabled();
        expect(post).toHaveBeenCalledExactlyOnceWith("/dialog/sessions", {
            bundleId: "practice", modeId: "custom", scenarioId: "fish", personaId: "exit", difficulty: "expert",
        });
        const path = channel === "voice" ? "/voice" : "";
        await waitFor(() => expect(push).toHaveBeenCalledExactlyOnceWith(`/dialog/practice/custom${path}?session=train%201`));
    });

    it("позволяет примерить другой характер и вернуть рекомендованный вариант", async () => {
        const post = vi.spyOn(apiClient, "post").mockResolvedValue({ id: "second" });
        setup(catalog, "view=scenarios");
        fireEvent.click(screen.getByRole("button", { name: /Настроить разговор · Хлеб к открытию/ }));
        const modal = within(screen.getByRole("dialog"));
        const picker = modal.getByLabelText("Психотип клиента");
        expect(picker).toHaveDisplayValue("По сценарию · Берёт паузу");
        fireEvent.change(picker, { target: { value: "total" } });
        expect(modal.getByLabelText("Ситуация")).toHaveValue("bakery");
        expect(modal.getByText("Проверяет договор.")).toBeVisible();
        fireEvent.click(modal.getByText("Примеры реплик"));
        expect(modal.getByText("«Сколько стоит доставка?»")).toBeVisible();
        expect(modal.getByText("«А если заберу сам?»")).toBeVisible();
        fireEvent.change(picker, { target: { value: "" } });
        expect(modal.getByText("«Вы вернёте деньги?»")).toBeVisible();
        fireEvent.change(modal.getByLabelText("Ситуация"), { target: { value: "setup" } });
        expect(picker).toHaveDisplayValue("По сценарию · Считает расходы");
        fireEvent.click(modal.getByRole("button", { name: "Начать чат" }));
        await waitFor(() => expect(push).toHaveBeenCalledOnce());
        expect(post).toHaveBeenCalledExactlyOnceWith("/dialog/sessions", {
            bundleId: "practice", modeId: "custom", scenarioId: "setup", difficulty: "standard",
        });
    });

    it("в настройках на телефоне сохраняет смену сценария и отменяет поиск без совпадений", async () => {
        const user = userEvent.setup();
        const post = vi.spyOn(apiClient, "post");
        setup();
        await user.click(screen.getByRole("button", { name: "Перенос данных" }));
        const modal = within(screen.getByRole("dialog"));
        const change = modal.getByRole("button", { name: "Сменить сценарий" });
        expect(change).toHaveAttribute("aria-expanded", "false");
        await user.click(change);
        expect(change).toHaveAttribute("aria-expanded", "true");
        await user.type(modal.getByRole("searchbox"), "рыба");
        await user.click(change);
        expect(modal.getByRole("heading", { name: "Рыба для ресторана" })).toBeVisible();
        expect(modal.getByLabelText("Психотип клиента")).toHaveValue("exit");
        await user.click(change);
        expect(modal.getByRole("searchbox")).toHaveValue("");
        await user.type(modal.getByRole("searchbox"), "абракадабра");
        expect(modal.getByText("Ничего не нашли")).toBeVisible();
        expect(modal.queryByRole("button", { name: "Начать чат" })).toBeNull();
        await user.click(change);
        expect(modal.getByRole("heading", { name: "Рыба для ресторана" })).toBeVisible();
        expect(modal.getByRole("button", { name: "Начать чат" })).toBeEnabled();
        expect(post).not.toHaveBeenCalled();
    });

    it("в режиме просмотра не предлагает запуск и возвращает фокус на карточку", async () => {
        const user = userEvent.setup();
        const post = vi.spyOn(apiClient, "post");
        setup({ ...catalog, previewOnly: true });
        const open = screen.getByRole("button", { name: "Перенос данных" });
        await user.click(open);
        const dialog = within(screen.getByRole("dialog"));
        expect(dialog.getByText("Предпросмотр тренировки")).toBeVisible();
        expect(dialog.queryByRole("button", { name: /Начать чат|Позвонить/ })).toBeNull();
        await user.selectOptions(dialog.getByLabelText("Психотип клиента"), "total");
        await user.keyboard("{Escape}");
        expect(open).toHaveFocus();
        expect(post).not.toHaveBeenCalled();
    });

    it("даёт повторить запрос каталога после ошибки", async () => {
        const get = vi.spyOn(apiClient, "get").mockRejectedValueOnce(new Error("offline")).mockResolvedValue(catalog);
        setup(null);
        expect(screen.getByRole("status")).toHaveTextContent("Загружаем библиотеку");
        expect(await screen.findByRole("alert")).toHaveTextContent("Не удалось загрузить библиотеку");
        fireEvent.click(screen.getByRole("button", { name: "Повторить" }));
        expect(await screen.findAllByRole("article")).toHaveLength(2);
        expect(get).toHaveBeenCalledTimes(2);
        expect(get).toHaveBeenCalledWith("/dialog/buyer-scenarios");
    });
});
