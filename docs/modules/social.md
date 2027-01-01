# Social. Друзья, обсуждения и чаты

[Все модули](README.md) · [Регистрация](../../backend/modules/Social/SocialModule.cs) · [HTTP](../contracts/http/social.md) · [SQL](../contracts/database/social.sql)

## Операции и данные

[Друзья](../../backend/modules/Social/Features/Friends/FriendController.cs), [чаты](../../backend/modules/Social/Features/Chat/ChatController.cs) и [обсуждения](../../backend/modules/Social/Features/Discuss/DiscussController.cs) требуют JWT и контекста организации. [Личная область](../../backend/modules/Social/Infrastructure/Identity/PersonalFriendScope.cs) разрешена на отмеченных операциях дружбы и чата при совпадении подписанного `org_id` с текущей областью. Для доступа к беседе проверяется участие пользователя. Обсуждения остаются в области команды.

Для открытия [командного чата](../../backend/modules/Social/Infrastructure/Identity/TeamChatAccess.cs) оба собеседника должны входить в организацию и хотя бы один должен быть её администратором. Состав и видимость пользователей определяет [IIdentityDirectory](../../backend/building-blocks/BuildingBlocks/Contracts/Identity/IIdentityDirectory.cs).

Схема `social` хранит связи друзей, обсуждения и проекции пользователей. В MongoDB остаются [беседы и сообщения](../../backend/modules/Social/Features/Chat/Services/Implementation/ChatConversationRepository.cs) в `chat_conversations`. Вложения находятся в MinIO. При переносе сохраняются `Mongo:DatabaseName` и `Storage:Social`.

## Связи и восстановление

[Проекция пользователя](../../backend/modules/Social/Eventing/UserReplicaHandler.cs) меняется в транзакции Identity. После фиксации заявки, принятия дружбы или ответа Social оповещает [Notification](notification.md). Для личного уведомления областью служит ID получателя.

Данные чата фиксируются отдельно в MongoDB. При сбое [задача сверки](../../backend/modules/Social/Eventing/SocialNotificationRecoveryService.cs) раз в две минуты [проверяет](../../backend/modules/Social/Eventing/SocialNotificationRecovery.cs) заявки, ответы, ожидающие уведомления чата и отметки прочтения за последние сутки в пределах периода работы монолита. Повтор учитывает текущих участников и статус сообщения. Через [IChatReadState](../../backend/building-blocks/BuildingBlocks/Contracts/Social/IChatReadState.cs) Notification проверяет непрочитанное сообщение перед отложенным письмом.

[Границы доступа](../migrations/monolith/access.md) · [Сверка уведомлений](../../tests/backend/Social.Tests/Integration/SocialRecoveryIntegrationTests.cs) · [Изоляция данных](../../tests/backend/Social.Tests/Integration/SocialTenantIsolationIntegrationTests.cs)
