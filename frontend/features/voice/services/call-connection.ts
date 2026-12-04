import { ApiError, apiClient } from "@/shared/api/api-client";

interface Allowance {
    remainingMs: number;
    leaseMs: number;
}

export function callLimitMessage() {
    return navigator.language.toLowerCase().startsWith("en")
        ? "You’ve used your five minutes of audio calls."
        : "Вы использовали все пять минут аудиозвонков.";
}

function connectionError(error: unknown) {
    const english = navigator.language.toLowerCase().startsWith("en");
    if (error instanceof ApiError && error.status === 429) return new Error(callLimitMessage());
    if (error instanceof ApiError && error.status === 409) {
        return new Error(english ? "The call is already open or has ended." : "Звонок уже открыт или завершён.");
    }
    return new Error(english ? "Couldn’t connect the call." : "Не удалось подключить звонок.");
}

/** Keeps the server-side clock running while the microphone or the other person's audio is live. */
export class CallConnection {
    readonly id = crypto.randomUUID();
    private readonly path: string;
    private stopped = false;
    private renewTimer?: ReturnType<typeof setTimeout>;
    private expiryTimer?: ReturnType<typeof setTimeout>;

    constructor(session: string, private readonly onExpired: (error: Error) => void, exercise = false) {
        const target = exercise ? `voice/exercises/${encodeURIComponent(session)}` : `sessions/${encodeURIComponent(session)}/voice`;
        this.path = `/dialog/${target}/calls/${this.id}`;
    }

    async open() {
        const sent = performance.now();
        try {
            const allowance = await apiClient.post<Allowance>(this.path, {}, { timeoutMs: 10000 });
            if (this.stopped) {
                this.disconnect();
                return null;
            }
            this.schedule(allowance, sent);
            return allowance.remainingMs;
        } catch (error) {
            throw connectionError(error);
        }
    }

    private schedule(allowance: Allowance, sent: number) {
        clearTimeout(this.expiryTimer);
        const lifetimeEnds = allowance.remainingMs <= allowance.leaseMs;
        const leaseMs = Math.max(0, allowance.leaseMs - (performance.now() - sent));
        this.expiryTimer = setTimeout(() => this.onExpired(lifetimeEnds
            ? new Error(callLimitMessage()) : connectionError(null)), leaseMs);
        if (!lifetimeEnds) this.renewTimer = setTimeout(() => void this.renew(), leaseMs / 2);
    }

    private async renew() {
        const sent = performance.now();
        try {
            const allowance = await apiClient.put<Allowance>(this.path, {});
            if (!this.stopped) this.schedule(allowance, sent);
        } catch (error) {
            if (!this.stopped) this.onExpired(connectionError(error));
        }
    }

    close() {
        if (this.stopped) return;
        this.stopped = true;
        clearTimeout(this.renewTimer);
        clearTimeout(this.expiryTimer);
        this.disconnect();
    }

    private disconnect() {
        void apiClient.delete(this.path).catch(() => { /* An interrupted connection expires on the server. */ });
    }
}
