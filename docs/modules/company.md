# Company. Компании клиентов и повторные контакты

[Все модули](README.md) · [Регистрация](../../backend/modules/Company/CompanyModule.cs) · [HTTP](../contracts/http/company.md) · [SQL](../contracts/database/company.sql)

## Операции и данные

[Контроллер компаний](../../backend/modules/Company/Features/Companies/Endpoints/CompanyController.cs) принимает запросы с JWT в текущей области доступа. Владелец ведёт карточки клиентов, контакты, журнал звонков и сроки следующего действия. Он может подготовить сводку, оценить готовность к разговору и потренироваться. При доступе к вложенной записи проверяют также владельца компании. Членство в общей команде само по себе не открывает чужие карточки.

Схема `company` хранит карточки и связанную историю, включая тренировочные звонки, персонажей и состояние напоминаний. Настройки `Companies` задают ограничения запросов к [ICompanyAi](../../backend/building-blocks/BuildingBlocks/Contracts/Ai/ICompanyAi.cs). [Сценарий](../../backend/modules/Company/Features/Companies/Services/Implementation/CompanyService.cs) закрывает транзакцию чтения до обращения к AI и повторно проверяет владельца перед записью. Откат SQL не отменяет выполненный запрос к нему.

## Связи и восстановление

[Фоновая задача](../../backend/modules/Company/Features/Companies/FollowUpReminders/FollowUpReminderBackgroundService.cs) по умолчанию каждые пять минут проверяет сроки отдельно для каждой организации. Параметры `FollowUpReminder` задают интервал, размер выборки и число попыток.

1. [Обработчик](../../backend/modules/Company/Features/Companies/FollowUpReminders/FollowUpReminderService.cs) фиксирует в SQL захват записи на пять минут.
2. После фиксации он отправляет `company.followup.due` в [Notification](notification.md). Ключ повтора зависит от компании и срока.
3. Следующая транзакция отмечает `FollowUpNotifiedAt` только при подтверждении и совпадении срока и идентификатора захвата. Перенос срока во время отправки сохраняет новое напоминание.

При отказе получателя задача повторяет попытку, затем освобождает запись до следующего обхода. При падении процесса ожидают окончания захвата. Защита от второй доставки ограничена временем хранения ключа в Redis.

[Карточки клиентов](../product/companies.md) · [Сценарии модуля](../../tests/backend/Company.Tests/Integration/CompanyModuleIntegrationTests.cs) · [Изоляция данных](../../tests/backend/Company.Tests/Integration/CompanyTenantIsolationIntegrationTests.cs)
