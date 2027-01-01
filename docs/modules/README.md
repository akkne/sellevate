# Модули Sellevate.Api

[План миграции](../migrations/monolith/README.md) · [Карта документации](../README.md) · [Контракты HTTP](../api-schema.md) · [Схема данных](../database-schema.md)

Карточки описывают рабочую ветку `refactor/modular-monolith`. Порядок переноса и проверку готовности установки см. в [регламенте переключения](../migrations/monolith/cutover.md). [Хост](../../backend/host/Sellevate.Api/Program.cs) загружает [девять модулей](../../backend/host/Sellevate.Api/ApiModules.cs) в одном процессе.

| Модуль | За что отвечает | Где хранит данные |
| --- | --- | --- |
| [Identity](identity.md) | Учётная запись, вход, членство, роли, аватары | `identity`, MinIO |
| [Organization](organization.md) | Реестр организаций, профиль, заявки на демо | `organization` |
| [Company](company.md) | Личные карточки клиентов, звонки, повторные контакты | `company` |
| [AI](ai.md) | Диалоги, оценка, голос, провайдеры и квоты | `ai`, MongoDB, Redis |
| [Learning](learning.md) | Курс, попытки, назначения и разборы | `learning`, Redis |
| [Social](social.md) | Друзья, обсуждения и чаты | `social`, MongoDB, MinIO |
| [Notification](notification.md) | Входящие, предпочтения, отправка писем | Redis |
| [Gamification](gamification.md) | XP, достижения, серии и лиги | `gamification`, Hangfire |
| [Analytics](analytics.md) | События интерфейса, метрики воронки, присутствие | Отдельный Redis аналитики |

## Общие правила

- В [новой базе PostgreSQL](../migrations/monolith/database.md) у семи модулей отдельные схемы и истории EF. Таблицы Hangfire обслуживают расписание. Изменения своей схемы выполняет владелец. Между модулями передают DTO через [интерфейсы](../../backend/building-blocks/BuildingBlocks/Contracts/) и события. Запросы к чужому контексту EF в обход владельца исключены.
- [Контекст запроса](../../backend/building-blocks/BuildingBlocks/Tenancy/TenantContextMiddleware.cs) и [политики ролей](../../backend/building-blocks/BuildingBlocks/Tenancy/AuthorizationPolicies.cs) задают область доступа. Сценарий дополнительно проверяет владельца, членство и целевую организацию. Фоновая работа явно выбирает системный контекст или организацию. См. [матрицу доступа](../migrations/monolith/access.md) и [эксплуатацию RLS](../operations/tenancy.md).
- Сценарий поднимает событие до `SaveChangesAsync`. [Перехватчик EF](../../backend/building-blocks/BuildingBlocks/Messaging/ModuleEventInterceptor.cs) и [диспетчер](../../backend/building-blocks/BuildingBlocks/Messaging/LocalEventDispatcher.cs) выполняют обязательные SQL-обработчики в общей транзакции. Ошибка отменяет изменения вместе с проекциями. MongoDB, MinIO, Redis и внешние провайдеры требуют отдельной сверки.
- После фиксации SQL обработчики `AfterCommit` работают в процессе. Сбой регистрируется в журнале и `sellevate_module_events_total`. Автоматический повтор зависит от сохранённой предметной записи. Для сверок за сутки нижнюю границу задаёт более поздний из двух моментов — 24 часа назад или время активации из `learning."__MonolithActivation"` (`SinceUtc`). Более ранние пропуски проверяют отдельно по [карте событий](../migrations/monolith/events.md).
- [Настройки](../../backend/host/Sellevate.Api/appsettings.json) общие. При передаче [фоновых задач](../operations/jobs.md) включайте `BackgroundJobs:Enabled` на одном хосте после остановки прежних обработчиков. Запуск `--migrate-only` выполняет [инициализацию](../../backend/host/Sellevate.Api/ModuleDatabase.cs) без HTTP и фонового опроса. Для переноса существующих данных отключите `Database:Seed`.

При изменении границы модуля обновите его карточку и [связанные документы](../migrations/monolith/documentation.md). Проверьте [состав хоста](../../tests/backend/Api.Tests/), [маршруты](../../tests/backend/RouteParity.Tests/) и [сквозные сценарии](../../tests/backend/MonolithSystem/README.md).
