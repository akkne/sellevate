import { ErrorState } from "@/shared/components";
import { isPracticeServiceUnavailable } from "@/features/dialog/hooks/use-dialog";
import { usePracticeLanguage } from "@/features/dialog/hooks/use-practice-language";

export function PracticeLoadError({ error, onRetry }: { error: Error; onRetry: () => void }) {
    const english = usePracticeLanguage() === "en";
    const unavailableMessage = english
        ? "Waiting for the practice service. This page will retry automatically."
        : "Ждём ответа сервиса практик. Страница повторит запрос автоматически.";

    return (
        <ErrorState
            title={english ? "Could not load practices" : "Не удалось загрузить практики"}
            message={isPracticeServiceUnavailable(error) ? unavailableMessage : error.message}
            retryLabel={english ? "Retry" : "Повторить"}
            onRetry={onRetry}
        />
    );
}
