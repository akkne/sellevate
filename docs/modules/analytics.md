# Analytics. События интерфейса и метрики

[Все модули](README.md) · [Регистрация](../../backend/modules/Analytics/AnalyticsModule.cs) · [HTTP](../contracts/http/analytics.md)

## Операции и данные

[Контроллер](../../backend/modules/Analytics/Features/Tracking/TrackingController.cs) принимает запросы с JWT. Для `POST /tracking/events` допустимы только [известные события и страницы](../../backend/modules/Analytics/Features/Tracking/Services/Implementation/UsageEventRecorder.cs). Для `POST /tracking/presence/ping` дополнительно нужны пользователь и организация из проверенного контекста. При ошибке записи присутствия контроллер журналирует сбой и возвращает 204.

Модуль хранит присутствие и ключи защиты от повторов в отдельном Redis по `ConnectionStrings:AnalyticsRedis`. Своей схемы PostgreSQL нет. Метрики Prometheus агрегируются по платформе. Параметры `Presence` по умолчанию задают пятиминутное окно активности, [обновление показателя](../../backend/modules/Analytics/Features/Presence/Services/Implementation/PresenceGaugeUpdaterService.cs) каждые 20 секунд и очистку каждые пять минут.

## Связи и восстановление

После фиксации SQL [обработчик](../../backend/modules/Analytics/Features/Funnels/Eventing/FunnelEventsHandler.cs) учитывает регистрации, завершённые упражнения, XP, выдачу назначений и переходы между статусами. [Счётчики](../../backend/modules/Analytics/Features/Funnels/Services/Implementation/FunnelEventRecorder.cs) различают операции по ID пользователя, попытки, начисления или назначения с адресатом. Для перехода учитываются также число попыток и статус. При повторной сверке уведомления о назначении счётчик выдач не растёт.

[Фоновая сверка](../../backend/modules/Analytics/Features/Funnels/Eventing/FunnelRecoveryService.cs) раз в пять минут запрашивает регистрации у [Identity](../../backend/building-blocks/BuildingBlocks/Contracts/Identity/IIdentityNotifications.cs) и XP у [Gamification](../../backend/building-blocks/BuildingBlocks/Contracts/Gamification/IGamificationRecovery.cs) за последние сутки в пределах периода работы монолита. После успешного обхода следующий охватывает новые записи с перекрытием в пять минут. Ключи повторов хранятся семь дней. При остановке между записью ключа и обновлением счётчика метрика может оказаться неполной. Прогресс и баланс проверяют по исходным записям Learning и Gamification.

[Ограничения повтора](../migrations/monolith/events.md) · [Тесты Redis](../../tests/backend/Analytics.Tests/Integration/AnalyticsRedisTests.cs) · [Проверки HTTP](../../tests/backend/Analytics.Tests/Integration/TrackingControllerTests.cs)
