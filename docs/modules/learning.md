# Learning. Курс, назначения и разборы

[Все модули](README.md) · [Регистрация](../../backend/modules/Learning/LearningModule.cs) · [HTTP](../contracts/http/learning.md) · [SQL](../contracts/database/learning.sql)

## Операции и данные

Ученик с JWT открывает [уроки и упражнения](../../backend/modules/Learning/Features/Exercises/ExerciseController.cs), отправляет ответы и видит свой прогресс. Администратор организации управляет [назначениями](../../backend/modules/Learning/Features/Admin/AdminAssignmentsController.cs) для своей команды. Состав и права участников проверяются через [IIdentityDirectory](../../backend/building-blocks/BuildingBlocks/Contracts/Identity/IIdentityDirectory.cs).

[«Обучение by Sellevate»](../product/content.md) состоит из четырёх блоков по пять уроков. Схема `learning` хранит содержание, версии, попытки, назначения и [разборы диалогов](../../backend/modules/Learning/Features/DialogReviews/Services/Implementation/DialogReviewService.cs). При переносе сохраняются история и связи с версиями. Для чистой установки упражнения загружают через `/admin/import`. Временная переписка [внутри упражнения](../../backend/modules/Learning/Features/Exercises/Services/Implementation/ExerciseDialogService.cs) хранится в Redis до истечения `ExerciseDialog:ChatStateTtlHours`. Потеря ключа прерывает практику. `Assignments` задаёт сроки оповещения и интервал обхода.

## Связи и восстановление

[ILearningAi](../../backend/building-blocks/BuildingBlocks/Contracts/Ai/ILearningAi.cs) отвечает за оценку и подготовку материалов. В обратную сторону [ILearningQueries](../../backend/building-blocks/BuildingBlocks/Contracts/Learning/ILearningQueries.cs) выдаёт контекст практики и навыки. Попытка, проверка порога и XP в [Gamification](gamification.md) фиксируются в одной транзакции. Для `dialog.evaluated` [проверка порога](../../backend/modules/Learning/Eventing/AssignmentThresholdHandler.cs) учитывает исходное время оценки. Счётчики и уведомления обновляются после фиксации.

- При повторе [ручного напоминания](../../backend/modules/Learning/Features/Assignments/Services/Implementation/AssignmentReminderService.cs) передавайте прежний UUID в `Idempotency-Key`. Для нового напоминания нужен другой UUID. Без заголовка сервер создаёт новый ключ при каждом вызове.
- [Обход сроков](../../backend/modules/Learning/Features/Assignments/AssignmentDeadlineSweepService.cs) по умолчанию раз в 30 минут возобновляет запросы `AssignmentReminderRequests` и [сверяет уведомления](../../backend/modules/Learning/Features/Assignments/Services/Implementation/LearningNoticeReconciliation.cs) по неначатым назначениям и разборам за последние сутки в пределах периода работы монолита.
- [Отдельные задачи](../operations/jobs.md) повторяют назначения, продолжают генерацию и адаптацию по сохранённому состоянию.

[Генерация](../product/generation.md) · [Сценарии модуля](../../tests/backend/Learning.Tests/Integration/LearningModuleIntegrationTests.cs) · [Изоляция данных](../../tests/backend/Learning.Tests/Integration/LearningTenantIsolationIntegrationTests.cs)
