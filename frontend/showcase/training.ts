import type { Exchange } from "./domain";

export interface Line {
    text: string;
    ended: boolean;
    signature: string;
}

export interface Draft {
    turns: Exchange[];
    line?: Line;
    text: string;
    started?: number;
}

export interface Feedback {
    passed: boolean;
    advice: string;
    alternative: string;
}

interface Services {
    model: string;
    voice: boolean;
    transcription: "service" | "browser";
}

export async function services(signal: AbortSignal): Promise<Services> {
    const response = await fetch("/api/status", { signal, credentials: "omit" });
    if (!response.ok) throw new Error("Стенд не отвечает. Проверьте подключение и повторите.");
    return response.json();
}

export async function send(method: string, data: object, signal: AbortSignal) {
    const binary = data instanceof ArrayBuffer;
    const response = await fetch(`/api/${method}`, {
        method: "POST", credentials: "omit", signal, body: binary ? data : JSON.stringify(data),
        headers: { "Content-Type": binary ? "audio/wav" : "application/json", "X-Sellevate-Demo": "1" },
    });
    if (response.status === 429) throw new Error("Сервис занят или достигнут лимит. Повторите позже.");
    if (!response.ok) throw new Error("Нет ответа от сервиса. Попробуйте ещё раз.");
    return response;
}

export async function ask<T>(method: "dialog" | "lesson" | "review" | "knowledge", data: object, signal: AbortSignal): Promise<T> {
    try {
        return await (await send(method, data, signal)).json();
    } catch (error) {
        if (error instanceof Error && !(error instanceof TypeError) && !(error instanceof SyntaxError)) throw error;
        throw new Error("Не удалось связаться с Astra. Проверьте соединение и повторите.");
    }
}
