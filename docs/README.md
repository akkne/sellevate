# Карта документации

## С чего начать

- Для новой установки прочитайте [порядок запуска](../README.md) и [руководство по эксплуатации](../infra/README.md).
- Для установки с семью базами используйте [план миграции](migrations/monolith/README.md), [перенос данных](migrations/monolith/database.md), [подготовку ролей](migrations/monolith/access.md) и [переключение с возможностью возврата](migrations/monolith/cutover.md). Результаты репетиции зафиксируйте в [протоколе](migrations/monolith/documentation.md).
- Для разработки начните с [архитектуры](architecture.md), [границ девяти модулей](modules/README.md), [стека](tech-stack.md), [правил кода](code-style.md) и [Git и CI](git/README.md).

## Что обновлять вместе с кодом

| Изменение | Документы и проверки |
| --- | --- |
| Пользовательский сценарий или объём этапа | [Функции](features-description.md), [карта экранов](screens.md), [план и приёмка](roadmap.md) |
| Интерфейс и общие правила компонентов | [Дизайн-система](design-system.md), [стиль кода](code-style.md) |
| Контракт, доступ или миграция | [Схема API](api-schema.md), [схема БД](database-schema.md), [снимки HTTP](contracts/http) и [DDL](contracts/database) в том же PR |
| Область ответственности, хранилище или зависимость | [Журнал решений](decisions/README.md), [архитектура](architecture.md), [карточки модулей](modules/README.md) |
| Новая интеграция, смена провайдера или отключение | [Карточки интеграций](integrations/README.md) и [стек](tech-stack.md) |
| Транзакция, повтор или расписание | [Обработка событий](migrations/monolith/events.md), [фоновые задачи](operations/jobs.md), [изоляция организаций](operations/tenancy.md) |
| Сборка, проверки или запуск | [Тестирование](testing/README.md), [Git и CI](git/README.md), [эксплуатация](../infra/README.md) |

## Практические руководства

- [Виртуальный покупатель и результаты испытаний](research/buyer/README.md), [психология и методика](research/buyer-behavior.md), [100 ситуаций и 50 ролей](research/buyer/library.md), [демонстрация без сети](../frontend/demos/buyer.html).
- [Стенд с синтетическими данными](demo/README.md), [показ на встрече](demo/meeting.md) и [сценарий ролика](demo/video.md).
- [Учебная библиотека](product/content.md), [типы упражнений](product/exercises.md) и [генерация материалов](product/generation.md).
- [Компании и тренировочные звонки](product/companies.md), [командные назначения](product/team.md), [учётная запись и уведомления](product/accounts.md).
- [Проверка двух организаций](testing/tenancy.md) и [контроль доступа PostgreSQL](../infra/tenancy/README.md).
- [Корпоративные продажи](sales/README.md), CRM, коммерческие предложения, протокол пилота и расчёт выгоды.
