import { afterEach, expect, it, vi } from "vitest";
import { apiClient } from "@/shared/api/api-client";
import { CallConnection } from "@/features/voice/services/call-connection";

afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
});

it("ends the call when its last seconds expire, including time spent waiting for a reply", async () => {
    vi.useFakeTimers();
    vi.spyOn(apiClient, "post").mockResolvedValue({ remainingMs: 1200, leaseMs: 1200 });
    const renew = vi.spyOn(apiClient, "put");
    const release = vi.spyOn(apiClient, "delete").mockResolvedValue(undefined);
    const expired = vi.fn(() => connection.close());
    const connection = new CallConnection("session", expired);
    await connection.open();
    await vi.advanceTimersByTimeAsync(1200);
    expect(expired).toHaveBeenCalledOnce();
    expect(release).toHaveBeenCalledOnce();
    expect(renew).not.toHaveBeenCalled();
});
