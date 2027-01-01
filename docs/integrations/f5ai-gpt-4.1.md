# F5 AI · gpt-4.1

Оценка и подготовка через настраиваемый шлюз. Конфигурация проверена по исходному коду 25 ноября 2026 года. Для выбора этого провайдера задайте `OPENAI_PROVIDER=F5Ai` и [параметры подключения](README.md). Доступность идентификатора зависит от каталога и аккаунта F5 AI. Заголовок авторизации — `X-Auth-Token`.

[Реализация](../../backend/modules/Ai/Features/Dialog/Services/Implementation/OpenAiChatService.cs) · [Контракт операции](../../backend/modules/Ai/Features/Dialog/Services/Implementation/OpenAiChatService.api.md) · [Документация провайдера](https://f5ai.ru/api).

23 декабря 2026 года для разбора переговоров добавлена структурированная оценка `dialog_grade`. Формат и способ проверки описаны в [контракте операции](../../backend/modules/Ai/Features/Dialog/Services/Implementation/OpenAiChatService.api.md). Внешний провайдер в этой проверке не вызывался.
