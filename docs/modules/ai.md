# AI. Диалоги, оценка и голос

[Все модули](README.md) · [Регистрация](../../backend/modules/Ai/AiModule.cs) · [HTTP](../contracts/http/ai.md) · [SQL](../contracts/database/ai.sql)

## Операции и данные

[Тренировочные диалоги](../../backend/modules/Ai/Features/Dialog/DialogController.cs) и [голосовой поток](../../backend/modules/Ai/Features/Voice/VoiceDialogController.cs) требуют JWT. [Репозиторий сессий](../../backend/modules/Ai/Features/Dialog/Services/Implementation/DialogSessionRepository.cs) ограничивает чтение областью запроса, личные операции привязаны к пользователю. Администратор организации просматривает [сессии команды](../../backend/modules/Ai/Features/Dialog/AdminDialogSessionsController.cs) и расход. Настройка [квот](../../backend/modules/Ai/Features/Quotas/AdminAiQuotaController.cs) требует прав администратора платформы.

Схема `ai` хранит настройки, проекции, квоты и записи расхода. В MongoDB остаются `dialog_sessions` и `voice_call_allowances`. Сохраните значение `Mongo:DatabaseName` конкретной установки. Redis используется для счётчиков и кеша. Конфигурация включает `AiQuotas`, `OpenAI`, `CodexService`, `Whisper`, `Voice` и `YandexTts`. См. [интеграции](../integrations/README.md).

Персональные исключения из лимитов звонков задаёт сервер в `Voice__UnlimitedAccountIds__0`, `Voice__UnlimitedAccountIds__1` и далее. По умолчанию список пуст. Для таких аккаунтов снимаются общий, суточный и месячный лимиты, но сохраняются квота организации, учёт времени и одно активное соединение на аккаунт. Исключение вычисляется по ID пользователя из JWT при чтении. После удаления настройки и перезапуска API снова учитывается уже потраченное время. См. [ответы API](../api-schema.md).

## Связи и восстановление

Через [ICompanyAi и ILearningAi](../../backend/building-blocks/BuildingBlocks/Contracts/Ai/) модуль разбирает звонки, генерирует и проверяет учебные материалы. [ILearningQueries](../../backend/building-blocks/BuildingBlocks/Contracts/Learning/ILearningQueries.cs) возвращает навыки и контекст практики без вызова модели. Изменения пользователя и профиля организации применяются в транзакции источника. Веса оценки обновляются после фиксации в [Gamification](gamification.md).

После сохранения оценки в MongoDB [обработчик](../../backend/modules/Ai/Features/Dialog/Services/Implementation/DialogEvaluationDelivery.cs) передаёт `dialog.evaluated` в Learning и Gamification. Изменение назначения и начисление XP фиксируются вместе в PostgreSQL. Лишь затем снимается `pendingEvaluation`. До подтверждения удаление диалога заблокировано.

[Фоновая сверка](../../backend/modules/Ai/Features/Dialog/Services/Implementation/DialogEvaluationRecovery.cs) раз в минуту выбирает до 32 документов. Повтор использует сохранённую оценку и ID сессии. Ручная и фоновая попытки разделяют захват на две минуты. [Отдельная задача](../../backend/modules/Ai/Infrastructure/Http/UpstreamConnectionWarmupService.cs) прогревает подключения к провайдерам.

[Проверка восстановления](../../tests/backend/Ai.Tests/Integration/DialogEvaluationRecoveryTests.cs) · [Изоляция данных](../../tests/backend/Ai.Tests/Integration/AiTenantIsolationIntegrationTests.cs) · [Поведение покупателя](../research/buyer/README.md)
