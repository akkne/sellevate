# Gamification. XP, серии и лиги

[Все модули](README.md) · [Регистрация](../../backend/modules/Gamification/GamificationModule.cs) · [HTTP](../contracts/http/gamification.md) · [SQL](../contracts/database/gamification.sql)

## Операции и данные

Пользователь с JWT видит [свой прогресс](../../backend/modules/Gamification/Features/Gamification/GamificationController.cs), [достижения](../../backend/modules/Gamification/Features/Achievements/AchievementController.cs) и [лигу](../../backend/modules/Gamification/Features/League/LeagueController.cs) в текущей области доступа. Менять [правила наград](../../backend/modules/Gamification/Features/Admin/AdminGamificationController.cs) и [управлять лигами](../../backend/modules/Gamification/Features/Admin/AdminLeaguesController.cs) могут администраторы платформы.

Схема `gamification` хранит завершённые действия, начисления, достижения, серии и результаты лиг. Секция `Gamification` содержит параметры модуля и расписаний. Состояние фоновых заданий сохраняет Hangfire в той же базе PostgreSQL.

## Связи и восстановление

[Изменения общих настроек](../../backend/modules/Gamification/Features/Gamification/Services/Implementation/GamificationSettingsService.cs) выполняются по очереди внутри процесса от чтения до передачи новых весов в AI. Чтение при отсутствии записи возвращает значения по умолчанию. Для запуска нескольких реплик понадобится синхронизировать их кэши.

[Обработчик завершений](../../backend/modules/Gamification/Eventing/CompletedActivityHandler.cs) получает от Learning ID попытки, урока или навыка, от AI получает ID сессии. [ActivityRecorder](../../backend/modules/Gamification/Features/Gamification/Services/Implementation/ActivityRecorder.cs) блокирует параллельное начисление для пары «организация, ученик» на время транзакции. Уникальность `CompletedActivities` учитывает также тип действия и его ID. При ошибке исходная SQL-операция и начисление откатываются вместе.

После фиксации Analytics получает сведения о XP, Notification обрабатывает награды с учётом настроек. Системный [IGamificationRecovery](../../backend/building-blocks/BuildingBlocks/Contracts/Gamification/IGamificationRecovery.cs) позволяет повторно прочитать начисления за интервал до суток. Импортированные награды без связи с действием исключаются. Изменённые веса оценки передаются в AI после фиксации и [загружаются при старте](../../backend/modules/Gamification/DependencyInjection/DialogWeightsInitializer.cs).

[Регистратор Hangfire](../../backend/modules/Gamification/DependencyInjection/GamificationRecurringJobRegistrar.cs) обновляет `daily-streak-reset` и `weekly-league-closure` под прежними именами. При сбое проверьте историю заданий, следующую дату и записи закрытой недели перед ручным повтором.

[Передача расписания](../migrations/monolith/cutover.md) · [Начисления](../../tests/backend/Gamification.Tests/Integration/GamificationModuleTests.cs) · [Сверка](../../tests/backend/Gamification.Tests/Integration/GamificationRecoveryTests.cs) · [Запуск](../../tests/backend/Gamification.Tests/Integration/GamificationStartupTests.cs)
