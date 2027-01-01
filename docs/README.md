# Карта документации

| Документ | Когда обновлять |
| --- | --- |
| [Функции](features-description.md), [карта экранов](screens.md), [план](roadmap.md) | При изменении пользовательского сценария или объёма этапа |
| [Архитектура](architecture.md), [стек](tech-stack.md) | При выборе границ, зависимостей и технологий |
| [Стиль кода](code-style.md), [дизайн-система](design-system.md) | При изменении общих правил реализации и интерфейса |
| [Схема API](api-schema.md), [схема БД](database-schema.md) | В PR с изменением контракта или миграцией |
| [Журнал решений](decisions/README.md) | При каждом принятом решении |
| [Переход к модульному монолиту](migrations/monolith/README.md) | [Перенос PostgreSQL](migrations/monolith/database.md), [замена Kafka и outbox](migrations/monolith/events.md), [порядок ведения документации](migrations/monolith/documentation.md) |
| [Карточки интеграций](integrations/README.md) | До реализации адаптера, при изменении API и при отключении |
| [Git и CI](git/README.md), [Docker и выкладка](../infra/README.md) | При изменении проверок, настроек репозитория или порядка запуска |

## Практические руководства

- [Виртуальный покупатель и результаты испытаний](research/buyer/README.md), [психология и методика](research/buyer-behavior.md), [100 ситуаций и 50 ролей](research/buyer/library.md), [демонстрация без сети](../frontend/demos/buyer.html).

- [Стенд с синтетическими данными](demo/README.md), [показ на встрече](demo/meeting.md) и [сценарий ролика](demo/video.md).
- [Учебная библиотека](product/content.md), [типы упражнений](product/exercises.md) и [генерация материалов](product/generation.md).
- [Компании и тренировочные звонки](product/companies.md), [командные назначения](product/team.md), [учётная запись и уведомления](product/accounts.md).
- [Изоляция организаций](operations/tenancy.md), [фоновые задачи](operations/jobs.md), [процедура раскатки](../infra/tenancy/README.md).
- [Тестирование и приёмка](testing/README.md), [проверка на двух организациях](testing/tenancy.md).
- [Корпоративные продажи](sales/README.md), CRM, коммерческие предложения, протокол пилота и расчёт выгоды.
