"use client";

import { useInterfaceText } from "@/shared/hooks/use-interface-text";
import { Icon } from "./icon";
import { Button } from "./button";

interface ErrorStateProps {
    title?: string;
    message?: string;
    /** Shows a retry button when provided. */
    onRetry?: () => void;
    retryLabel?: string;
    compact?: boolean;
}

/** Shared data-fetch error block with optional retry. */
export function ErrorState({
    title,
    message,
    onRetry,
    retryLabel,
    compact = false,
}: ErrorStateProps) {
    const text = useInterfaceText();
    return (
        <div
            className={`studio-state flex flex-col items-center justify-center text-center ${compact ? "py-8" : "py-16"}`}
            role="alert"
        >
            <div className="w-14 h-14 rounded-2xl bg-bad-soft flex items-center justify-center mb-4">
                <Icon name="warning" size="lg" className="text-bad" />
            </div>
            <h3 className="font-medium text-ink mb-1">{title ?? text("Что-то пошло не так", "Something went wrong")}</h3>
            <p className="text-sm text-ink-3 max-w-sm mb-5">{message ?? text("Не удалось загрузить данные. Проверь подключение и попробуй снова.", "Check your connection and try again.")}</p>
            {onRetry && (
                <Button variant="secondary" onClick={onRetry}>
                    {retryLabel ?? text("Повторить", "Try again")}
                </Button>
            )}
        </div>
    );
}
