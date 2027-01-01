# OpenAI · gpt-4.1

Оценка упражнений, подготовка и разбор. Конфигурация проверена по исходному коду 25 ноября 2026 года. Для прямого вызова задайте `OPENAI_PROVIDER=OpenAi`, `OPENAI_API_KEY` и `OPENAI_OPEN_QUESTION_MODEL=gpt-4.1`. Авторизация — Bearer.

[Реализация](../../backend/modules/Ai/Features/Dialog/Services/Implementation/OpenAiChatService.cs) · [Контракт операции](../../backend/modules/Ai/Features/Dialog/Services/Implementation/OpenAiChatService.api.md) · [Документация провайдера](https://developers.openai.com/api/docs/models/gpt-4.1).

23 декабря 2026 года для разбора переговоров добавлена структурированная оценка `dialog_grade`. Формат и способ проверки описаны в [контракте операции](../../backend/modules/Ai/Features/Dialog/Services/Implementation/OpenAiChatService.api.md). Внешний провайдер в этой проверке не вызывался.
