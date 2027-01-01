import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import AssignmentDetailPage from "@/app/(org)/org/assignments/[assignmentId]/page";

vi.mock("next/navigation", () => ({
    useParams: () => ({ assignmentId: "23be6a07-e846-4fa8-9861-fa92ce392c47" }),
    useSearchParams: () => new URLSearchParams("action=remind&scope=not_started"),
    useRouter: () => ({ push: vi.fn() }),
}));

const assignment = {
    title: "Тренировка",
    status: "active",
    audience: { kind: "whole_team" },
    audienceKind: "whole_team",
    sourceType: "training",
    deadline: null,
    opensAt: null,
    repeatSchedule: null,
    content: [],
};
const dashboard = {
    assignment,
    series: [],
    rows: [],
    rosterKnown: true,
    funnel: {
        assignedCount: 1, startedCount: 0, notStartedCount: 1, completedCount: 0,
        failedThresholdCount: 0, leftOrganizationCount: 0, assignedActiveCount: 1,
    },
};

async function openReminder() {
    vi.spyOn(navigator, "language", "get").mockReturnValue("en-US");
    localStorage.setItem("accessToken", "first-token");
    const send = vi.fn<(url: string, init: RequestInit) => Promise<Response>>();
    vi.stubGlobal("fetch", (url: string, init: RequestInit) => {
        if (url.includes("/remind?")) return send(url, init);
        if (url.endsWith("/auth/refresh")) return Response.json({ accessToken: "second-token" });
        return Response.json(url.endsWith("/dashboard") ? dashboard : assignment);
    });
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(<QueryClientProvider client={client}><AssignmentDetailPage /></QueryClientProvider>);
    await screen.findByRole("dialog", { name: "Напомнить о задании" });

    return {
        user: userEvent.setup(),
        send,
        confirm: () => screen.getByRole("button", { name: "Отправить напоминание" }),
        headers: (index: number) => new Headers(send.mock.calls[index][1].headers),
    };
}

afterEach(() => {
    localStorage.clear();
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
});

describe("assignment reminder request identity", () => {
    it("retries the same confirmation after a lost response and token refresh, then starts a new request", async () => {
        const { user, send, confirm, headers } = await openReminder();
        send.mockRejectedValueOnce(new TypeError("Failed to fetch"))
            .mockResolvedValueOnce(Response.json({}, { status: 401 }))
            .mockResolvedValueOnce(Response.json({ notifiedCount: 1, scope: "not_started" }))
            .mockResolvedValueOnce(Response.json({ notifiedCount: 1, scope: "not_started" }));
        expect(send).not.toHaveBeenCalled();
        confirm().focus();
        await user.keyboard("{Enter}");
        expect(await screen.findByRole("alert")).toHaveTextContent("Проверьте подключение");
        const key = headers(0).get("Idempotency-Key");
        expect(key).toMatch(/^[a-f0-9]{8}-[a-f0-9]{4}-4[a-f0-9]{3}-[89ab][a-f0-9]{3}-[a-f0-9]{12}$/);

        await user.click(confirm());
        expect(await screen.findByText(/Запрос на отправку принят/)).toBeInTheDocument();
        expect(send).toHaveBeenCalledTimes(3);
        expect(headers(1).get("Idempotency-Key")).toBe(key);
        expect(headers(2).get("Idempotency-Key")).toBe(key);
        expect(headers(1).get("Authorization")).toBe("Bearer first-token");
        expect(headers(2).get("Authorization")).toBe("Bearer second-token");
        expect(send.mock.calls[2][1]).toMatchObject({ method: "POST", credentials: "include", body: "{}" });
        expect(send.mock.calls[2][0]).toMatch(/\/admin\/assignments\/23be6a07-e846-4fa8-9861-fa92ce392c47\/remind\?scope=not_started$/);

        await user.click(screen.getByRole("button", { name: /Напомнить тем, кто не начал/ }));
        await user.click(confirm());
        await screen.findByText(/Запрос на отправку принят/);
        expect(headers(3).get("Idempotency-Key")).toBeTruthy();
        expect(headers(3).get("Idempotency-Key")).not.toBe(key);
    });

    it("discards failed attempts on audience change and dismissal, blocking changes during delivery", async () => {
        const { user, send, confirm, headers } = await openReminder();
        let respond!: (response: Response) => void;
        send.mockImplementationOnce(() => new Promise((resolve) => { respond = resolve; }))
            .mockRejectedValue(new TypeError("Failed to fetch"));
        const dialog = screen.getByRole("dialog");
        await user.click(confirm());
        const everyone = within(dialog).getByRole("radio", { name: /всем, кто не закончил/ });
        await waitFor(() => expect(everyone).toBeDisabled());
        await user.click(within(dialog).getByRole("button", { name: "Закрыть" }));
        expect(dialog).toBeInTheDocument();
        respond(Response.json({}, { status: 503 }));
        await screen.findByRole("alert");
        await user.click(everyone);
        expect(screen.queryByRole("alert")).toBeNull();
        await user.click(confirm());
        await screen.findByRole("alert");
        expect(send.mock.calls[1][0]).toMatch(/\/remind\?scope=unfinished$/);

        await user.keyboard("{Escape}");
        expect(screen.queryByRole("dialog")).toBeNull();
        await user.click(screen.getByRole("button", { name: /Напомнить всем, кто не закончил/ }));
        expect(screen.queryByRole("alert")).toBeNull();
        await user.click(confirm());
        await screen.findByRole("alert");
        expect(new Set([0, 1, 2].map((index) => headers(index).get("Idempotency-Key"))).size).toBe(3);
    });
});
