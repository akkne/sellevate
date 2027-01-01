# Фоновые задачи

[Хост API](../../backend/host/Sellevate.Api/Program.cs) запускает задачи в том же процессе, что и HTTP. В рабочей установке держите одну реплику с `MONOLITH_BACKGROUND_JOBS_ENABLED=true` (`BackgroundJobs:Enabled`). Перед запуском остановите прежних исполнителей. Считайте момент старта API возможным началом записи, даже если доступ для пользователей ещё закрыт. В режиме `--migrate-only` расписания и HTTP не запускаются.

Системный обход использует роль `sellevate_jobs`. Для обработки конкретной организации создавайте отдельную область с её идентификатором до получения контекста БД. [Права ролей](../migrations/monolith/access.md) и [проверка двух организаций](../testing/tenancy.md) охватывают как чтение, так и изменения от имени фоновой задачи.

## Расписания и условия повтора

Здесь приведены стандартные интервалы из [настроек API](../../backend/host/Sellevate.Api/appsettings.json) и параметров модулей. Для работающей установки проверьте переопределения в её окружении. Для циклов с ожиданием после работы учитывайте ещё и продолжительность обработки.

| Модуль и операция | Интервал | Что проверить |
| --- | --- | --- |
| Identity · [коды почты](../../backend/modules/Identity/Features/Auth/ExpiredEmailVerificationCleanupService.cs) и [refresh-токены](../../backend/modules/Identity/Features/Auth/ExpiredRefreshTokenCleanupService.cs) | 24 ч | Истёкшие записи и отозванные токены удаляются. Действующие сессии сохраняются |
| Company · [напоминания](../../backend/modules/Company/Features/Companies/FollowUpReminders/FollowUpReminderBackgroundService.cs) | 5 мин | Пакет до 100 карточек. Захват действует пять минут. Подтверждение относится к тому же сроку и захвату |
| Learning · [сроки и уведомления](../../backend/modules/Learning/Features/Assignments/AssignmentDeadlineSweepService.cs) | 30 мин | Горизонт напоминаний 24 часа. Проверьте получателей, дайджест руководителей, недавние назначения, ручные напоминания и разборы |
| Learning · [повторные назначения](../../backend/modules/Learning/Features/Assignments/AssignmentRepeatSweepService.cs) | 60 мин | При повторном обходе одного срока не появляется лишнее назначение |
| Learning · [генерация](../../backend/modules/Learning/Features/ContentGeneration/ContentGenerationSweepService.cs) и [адаптация](../../backend/modules/Learning/Features/ContentAdaptation/ContentAdaptationSweepService.cs) | 20 с | Проверьте сохранённый этап пакета и возобновление после истечения захвата |
| AI · [подготовка соединений](../../backend/modules/Ai/Infrastructure/Http/UpstreamConnectionWarmupService.cs) | 4 мин | Таймаут пять секунд на адрес. Отдельно проверьте доступность выбранного провайдера |
| AI · [применение сохранённых оценок](../../backend/modules/Ai/Features/Dialog/Services/Implementation/DialogEvaluationRecovery.cs) | Пауза 1 мин | До 32 документов за обход. Обрабатываются только `pendingEvaluation`. Захват на две минуты, попытка до 45 секунд. Новый вызов модели для сохранённой оценки не нужен |
| Social · [личные уведомления](../../backend/modules/Social/Eventing/SocialNotificationRecoveryService.cs) | 2 мин | Проверьте заявки в друзья, ответы, ожидающие уведомления по чатам, участников и прочтение |
| Notification · [сверка входящих](../../backend/modules/Notification/Eventing/NotificationRecoveryService.cs) | 5 мин | Проверьте недавние регистрации и включённые уведомления о наградах |
| Notification · [отложенные письма](../../backend/modules/Notification/Features/Notifications/Emails/Delayed/DelayedChatEmailDispatcherService.cs) | 30 с | По умолчанию ожидание пять минут. Перед отправкой повторно проверяется прочтение. При недоступной MongoDB проверка нового чата откладывается |
| Analytics · [присутствие](../../backend/modules/Analytics/Features/Presence/Services/Implementation/PresenceGaugeUpdaterService.cs) | 20 с | Проверьте отдельный Redis аналитики и очистку устаревших записей каждые пять минут |
| Analytics · [сверка воронки](../../backend/modules/Analytics/Features/Funnels/Eventing/FunnelRecoveryService.cs) | 5 мин | Проверьте недавние регистрации и начисления XP. Балансы и прогресс сверяйте по предметным таблицам |

## Gamification и Hangfire

При запуске HTTP [инициализатор](../../backend/modules/Gamification/DependencyInjection/DialogWeightsInitializer.cs) загружает веса оценки диалога даже при отключённых расписаниях. При включённых задачах [регистратор](../../backend/modules/Gamification/DependencyInjection/GamificationRecurringJobRegistrar.cs) обновляет прежние идентификаторы в схеме `hangfire`. Один сервер Hangfire запускает два рабочих потока.

| Идентификатор | Стандартное расписание | Действие |
| --- | --- | --- |
| `daily-streak-reset` | Ежедневно в 00:05 UTC | Сброс прерванных серий |
| `weekly-league-closure` | Каждые 15 минут | Проверка срока закрытия недельной лиги для каждой организации |

Проверьте очередную дату, журнал, активных исполнителей и состояние перенесённых заданий. Не запускайте для проверки вторую копию расписаний на тех же данных.

## После прерывания

1. Сверьте [метрики и журнал API](../../infra/README.md#наблюдаемость). Отберите ошибки `sellevate_module_events_total` по `phase`, `handler` и `event_type`. Ошибка до фиксации отменяет обязательные SQL-записи. После фиксации проверьте данные у получателя.
2. Сверка недавних событий Learning, Social, Notification и Analytics ограничена последними 24 часами и временем активации `learning."__MonolithActivation"`. После более длительного простоя отдельно разберите пропущенный интервал. Для сохранённых оценок AI критерием служит признак ожидающего применения.
3. Статус `skipped` при отключённой почте означает пропуск. Новые отправки возобновятся после настройки провайдера. При `unconfirmed` в Redis уточните результат у почтового провайдера. Сохраните ключ до завершения разбора. Автоматический повтор такого письма может создать дубль.
4. Пройдите [проверку изоляции](../../infra/tenancy/README.md), сверку по [карте событий](../migrations/monolith/events.md) и [приёмку переключения](../migrations/monolith/cutover.md). Запишите время первой новой записи или внешнего действия.
