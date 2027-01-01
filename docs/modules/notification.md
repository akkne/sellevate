# Notification. Входящие и письма

[Все модули](README.md) · [Регистрация](../../backend/modules/Notification/NotificationModule.cs) · [HTTP](../contracts/http/notification.md)

## Операции и данные

[Входящие](../../backend/modules/Notification/Features/Notifications/Endpoints/NotificationController.cs), счётчик непрочитанных, отметки прочтения и удаление ограничены пользователем из JWT и текущей областью. [Предпочтения](../../backend/modules/Notification/Features/Notifications/Endpoints/NotificationPreferencesController.cs) относятся ко всей учётной записи пользователя.

Данные, сроки писем и отметки доставки остаются в Redis по `ConnectionStrings:Redis`. Своей схемы PostgreSQL у модуля нет. Пользователь в активной организации видит также личное приветствие, входящие запросы в друзья, их подтверждения и сообщения чатов. Остальные личные записи и уведомления другой команды в эту выдачу не попадают. По умолчанию `NotificationStorage` ограничивает входящие 100 записями, срок ключа продлевается при записи на 30 дней. Входящие чата включены, уведомления о наградах требуют `RewardsInboxEnabled`. Уменьшение лимитов может привести к удалению старых записей.

## Связи и восстановление

[Обработчик событий](../../backend/modules/Notification/Eventing/NotificationEventHandler.cs) пополняет входящие после фиксации SQL либо по вызову Social для сохранённого сообщения. [Отправитель писем](../../backend/modules/Notification/Features/Notifications/Emails/NotificationEmailDispatcher.cs) проверяет адрес через [IIdentityNotifications](../../backend/building-blocks/BuildingBlocks/Contracts/Identity/IIdentityNotifications.cs). Нужны действующее членство в команде либо личная область самого получателя.

- [Обработчик отложенных писем](../../backend/modules/Notification/Features/Notifications/Emails/Delayed/DelayedChatEmailDispatcherService.cs) с настройками `NotificationEmail` по умолчанию откладывает письмо чата на пять минут и проверяет очередь каждые 30 секунд. Прочтение отменяет напоминание. Для новых записей с ID чата доступно подтверждение через [IChatReadState](../../backend/building-blocks/BuildingBlocks/Contracts/Social/IChatReadState.cs). При недоступности MongoDB проверка откладывается.
- [Сверка](../../backend/modules/Notification/Eventing/NotificationRecoveryService.cs) каждые пять минут проверяет регистрации и [награды](../../backend/building-blocks/BuildingBlocks/Contracts/Gamification/IGamificationRecovery.cs) за последние сутки в пределах периода работы монолита. После успешного обхода окно сужается до новых записей с перекрытием в пять минут. Напоминания о клиентах, учебные события и сообщения сверяют соответствующие модули.
- Если почта отключена или токен MailerSend пустой, некорректный либо шаблонный, отправка пропускается (`skipped`). Отложенное письмо снимается с очереди при обработке. При включении почты пропущенные письма автоматически не рассылаются.
- При `unconfirmed` сначала сверьте журнал почтового провайдера. Сохраните ключ доставки до выяснения результата. Потеря Redis или истечение срока ключа ограничивают защиту от повторной отправки.

[Разбор сбоев](../migrations/monolith/events.md) · [Фоновые задачи](../operations/jobs.md) · [Тесты Redis](../../tests/backend/Notification.Tests/Integration/NotificationRedisTests.cs)
