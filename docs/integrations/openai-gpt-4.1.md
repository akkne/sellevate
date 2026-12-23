# OpenAI · gpt-4.1

Оценка упражнений, подготовка и разбор. Конфигурация проверена по исходному коду 25 ноября 2026 года. Поддерживается в конфигурации по умолчанию при наличии ключа. Авторизация — Bearer.

[Реализация](../../backend/ai-service/Ai/Features/Dialog/Services/Implementation/OpenAiChatService.cs) · [Контракт операции](../../backend/ai-service/Ai/Features/Dialog/Services/Implementation/OpenAiChatService.api.md) · [Документация провайдера](https://developers.openai.com/api/docs/models/gpt-4.1).

23 декабря 2026 года для разбора переговоров в AI-сервисе добавлена структурированная оценка `dialog_grade`. Формат и способ проверки описаны в [контракте операции](../../backend/ai-service/Ai/Features/Dialog/Services/Implementation/OpenAiChatService.api.md). Внешний провайдер в этой проверке не вызывался.
