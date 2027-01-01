"use client";

import { useCallback } from "react";
import { useQueryClient } from "@tanstack/react-query";
import { completeDialogSession } from "./use-dialog";

export function useFinishDialog() {
    const cache = useQueryClient();

    return useCallback(async (sessionId: string) => {
        const feedback = await completeDialogSession(sessionId);
        void cache.invalidateQueries({ queryKey: ["dialog", "sessions"] });
        if (feedback) void cache.invalidateQueries({ queryKey: ["profile"] });
        return feedback;
    }, [cache]);
}
