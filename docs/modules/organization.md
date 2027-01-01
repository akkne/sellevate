# Organization. Организации и заявки на демо

[Все модули](README.md) · [Регистрация](../../backend/modules/Organization/OrganizationModule.cs) · [HTTP](../contracts/http/organization.md) · [SQL](../contracts/database/organization.sql)

## Операции и данные

[Подать заявку](../../backend/modules/Organization/Features/DemoRequests/Endpoints/DemoRequestController.cs) можно без учётной записи. Параметры `DemoRequests` задают адресата уведомления и интервал между отправками. [Разбор заявок](../../backend/modules/Organization/Features/DemoRequests/Endpoints/AdminDemoRequestController.cs), [ведение реестра](../../backend/modules/Organization/Features/Organizations/Endpoints/OrganizationController.cs), приостановка и возобновление работы организации доступны администраторам платформы. Создание организации и выдача доступа по заявке требуют `SuperAdmin`.

Внутри команды участник читает [профиль](../../backend/modules/Organization/Features/Organizations/Endpoints/OrganizationProfileController.cs) своей организации и может подготовить черновик. Менять профиль и применять черновик разрешено администратору организации. Схема `organization` хранит реестр, профили, заявки и состояние выдачи доступа.

## Связи и восстановление

Состояние организации записывается одновременно с [проекцией Identity](../../backend/modules/Identity/Eventing/OrganizationReplicaHandler.cs). Событие `organization.profile.updated` обновляет SQL-проекции AI и Learning в той же транзакции. Опубликованные версии уроков сохраняются.

[Выдача доступа](../../backend/modules/Organization/Features/DemoRequests/Services/Implementation/DemoRequestProvisioningService.cs) фиксирует заявку, организацию и проекцию Identity. Затем [IIdentityBootstrap](../../backend/building-blocks/BuildingBlocks/Contracts/Identity/IIdentityBootstrap.cs) приглашает администратора на закреплённый адрес. При ошибке повторите операцию для той же заявки. Сценарий использует созданную организацию и проверяет прежнее приглашение. После `AdminInvited` возвращает сохранённый результат. [Identity](../../backend/modules/Identity/Features/Organizations/Services/Implementation/OrganizationBootstrapService.cs) может вернуть ID уже записанного приглашения при ошибке почтового провайдера. Доставку письма проверьте отдельно.

[Заявка и её статус](../../backend/modules/Organization/Features/DemoRequests/Services/Implementation/DemoRequestService.cs) сохраняются до отправки писем. Сбой отправки попадает в журнал. Фоновой отправки приглашения нет. Параллельные повторы по одной заявке сериализует сессионная блокировка PostgreSQL. [Блокировка](../../backend/modules/Organization/Infrastructure/DemoRequestProvisioningLock.cs) занимает до одной дополнительной сессии на процесс API с обычными правами. Внутри процесса заявки ждут по очереди. Закрытие соединения освобождает блокировку. Для этой операции нужен прямой доступ к PostgreSQL либо прокси с привязкой к сессии.

[Роли](../migrations/monolith/access.md) · [Команда](../product/team.md) · [Интеграционные тесты](../../tests/backend/Organization.Tests/Integration/OrganizationModuleTests.cs)
