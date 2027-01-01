import { ErrorState } from "@/shared/components";
import { isPracticeServiceUnavailable } from "@/features/dialog/hooks/use-dialog";

export function PracticeLoadError({ error, onRetry }: { error: Error; onRetry: () => void }) {
    return (
        <ErrorState
            title="Не удалось загрузить практики"
            message={isPracticeServiceUnavailable(error)
                ? "Ждём ответа сервиса практик. Страница повторит запрос автоматически."
                : error.message}
            retryLabel="Повторить"
            onRetry={onRetry}
        />
    );
}
