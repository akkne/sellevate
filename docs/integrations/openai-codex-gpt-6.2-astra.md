# OpenAI Codex · gpt-6.2-astra

Активный провайдер текстовых промптов. Модель по умолчанию — `gpt-6.2-astra`, уровень рассуждения — `high`. Идентификатор и уровень сверены с каталогом локального CLI 0.172.0 25 ноября 2026 года. Доступ определяет аккаунт Codex.

[Контракт и параметры запуска](../../backend/codex-service/Codex/Infrastructure/CodexCompletionService.api.md) · [Реализация](../../backend/codex-service/Codex/Infrastructure/CodexCompletionService.cs)

Для потоковых реплик AI-сервис использует `CODEX_STREAMING_MODEL`, если переменная заполнена. На рабочем сайте это `gpt-6.2-sol`. Оценка, подготовка материалов и остальные текстовые операции сохраняют `CODEX_MODEL`.
