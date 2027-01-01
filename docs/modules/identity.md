# Identity. Учётные записи и доступ

[Все модули](README.md) · [Регистрация](../../backend/modules/Identity/IdentityModule.cs) · [HTTP](../contracts/http/identity.md) · [SQL](../contracts/database/identity.sql)

## Операции и данные

[Вход и регистрация](../../backend/modules/Identity/Features/Auth/AuthController.cs) доступны без JWT. Обновление сессии меняет токен в cookie HttpOnly. Для работы со своим профилем нужен токен доступа. [Пробная сессия](../../backend/modules/Identity/Features/Auth/DemoTokenController.cs) выдаётся без роли и организации, в Production маршрут возвращает 404.

[Состав команды](../../backend/modules/Identity/Features/Membership/Endpoints/MembershipsController.cs) видит администратор в пределах выбранной организации. Удаление участника через этот контроллер, [смена команды и вход от имени пользователя](../../backend/modules/Identity/Features/PlatformAdmin/Endpoints/PlatformAdminController.cs) требуют `SuperAdmin` платформы. При таком входе права зависят от действующей учётной записи.

Схема `identity` хранит пользователей, членство, приглашения, сессии и аудит. [Аватары](../../backend/modules/Identity/Features/Avatars/AvatarsController.cs) хранятся в MinIO. Чтение по ID публичное, загружать и удалять можно только свой аватар. Настройки включают `Jwt`, `Google`, `EmailVerification` и `Storage:Avatars`. При переключении сохраните параметры подписи JWT, издателя и аудиторию.

## Связи и восстановление

[Проекция организаций](../../backend/modules/Identity/Eventing/OrganizationReplicaHandler.cs) меняется вместе с реестром. Через [контракты Identity](../../backend/building-blocks/BuildingBlocks/Contracts/Identity/) модуль выдаёт разрешённый состав команды (`IIdentityDirectory`), проверяет получателей (`IIdentityNotifications`) и приглашает первого администратора (`IIdentityBootstrap`).

[Изменение пользователя](../../backend/modules/Identity/Eventing/UserEventPublisher.cs) обновляет SQL-проекции AI, Social, Learning и Gamification в одной транзакции. Аватар обновляют Learning и Gamification. После фиксации Notification обрабатывает изменения, Analytics учитывает регистрацию. Для регистраций действует [сверка за сутки](../migrations/monolith/events.md). Прерванную загрузку аватара проверяют по ключу MinIO. [Фоновые задачи](../operations/jobs.md) по умолчанию раз в сутки удаляют отозванные и истёкшие токены обновления, а также истёкшие коды подтверждения почты.

[Правила аккаунтов](../product/accounts.md) · [Проверки входа](../../tests/backend/Identity.Tests/Integration/AuthFlowTests.cs) · [Приостановка организации](../../tests/backend/Identity.Tests/Integration/OrganizationSuspensionTests.cs) · [Проверки членства](../../tests/backend/Identity.Tests/Integration/MembershipClaimsTests.cs)
