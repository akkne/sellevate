# Приёмка изоляции

## Автоматические проверки

Используйте отдельный тестовый PostgreSQL 17 с правами на создание временных баз и ролей. Параметры локального окружения приведены в [карте тестов](README.md). Не подключайте фикстуры к рабочему кластеру. Для Learning нужен `psql` в `PATH`. Запускайте команды из корня репозитория. При отсутствии хранилища часть локальных тестов может быть пропущена. Для приёмки убедитесь, что все выбранные сценарии выполнены.

```sh
python3 scripts/tenancy-boundary-lint.py backend
python3 scripts/tenancy-pool-lint.py backend
dotnet test tests/backend/Api.Tests -c Release --filter 'FullyQualifiedName~ApiIdentityTests|FullyQualifiedName~StorageGuardTests|FullyQualifiedName~TenantIndexMigrationTests'
dotnet test tests/backend/BuildingBlocks.Tests -c Release --filter 'FullyQualifiedName~Tenancy'
dotnet test tests/backend/Learning.Tests -c Release --filter 'FullyQualifiedName~LearningTenantIsolationIntegrationTests'
```

- [ApiIdentityTests](../../tests/backend/Api.Tests/ApiIdentityTests.cs) проверяют поддельные заголовки, подпись, издателя, аудиторию, срок действия токена, параллельные запросы и границу между платформенным и системным доступом.
- [StorageGuardTests](../../tests/backend/Api.Tests/StorageGuardTests.cs) сверяют семь историй, список таблиц, число защищённых таблиц и запрет разных целей для ролей.
- [TenantIndexMigrationTests](../../tests/backend/Api.Tests/TenantIndexMigrationTests.cs) создают случайную базу на `127.0.0.1` с портом `LOCAL_POSTGRES_PORT` или 5433. Они проверяют чистый старт и переход с исторического состояния EF, незавершённое построение индексов, откат при коллизии имени, сохранение строки и дополнительного индекса. Определения индексов после миграций сравниваются с параллельно построенными эталонными схемами EF. Вторая организация под ролью без обхода RLS может сохранить свой ключ, видит общую запись и не видит первую организацию. Повтор ключа в своей области отклоняется.
- [BuildingBlocks](../../tests/backend/BuildingBlocks.Tests/Tenancy) и [Learning](../../tests/backend/Learning.Tests/Integration/LearningTenantIsolationIntegrationTests.cs) проверяют транзакции, сброс контекста и фактическую изоляцию. Фикстуры этих двух проектов используют фиксированные имена временных БД и ролей. Не запускайте несколько экземпляров одной фикстуры в одном кластере. [SQL Learning](../../infra/tenancy/sql/40.10_learning_organization_indexes_concurrently.sql) только проверяет результат EF в тестовой базе.
- Для полной репетиции запустите [проверки переноса](../../tests/backend/MonolithMigration) и [прав доступа](../../tests/backend/MonolithAccess) по командам [CI](../../.github/workflows/verify.yml). Для них нужен Docker.

## Репетиция на копии

1. Выполните [перенос](../migrations/monolith/database.md) и проверьте копию до EF. Только после успешной сверки примените [миграции и права](../migrations/monolith/access.md).
2. Выполните `scripts/tenancy-verify.sh --check-data`. Ожидается код 0, семь историй, 52 защищённые таблицы и 147 индексов. [Описание проверок и границ](../../infra/tenancy/README.md).
3. В изолированной тестовой установке создайте организации A и B, по сотруднику и администратору в каждой. Создайте в A компанию, контакт, диалог, программу и назначение. В B проверьте списки, поиск, аналитику, кэш и вложения. Попытки чтения по ID и изменения записей A не должны раскрыть их содержимое или изменить состояние.
4. Проверьте JWT с неверной подписью и подмену заголовков организации и роли. Проверьте личное пространство, отзыв членства, права платформенного администратора, демо-режим и список участников чата. Чередуйте запросы A и B на одних соединениях пула.
5. Повторите действие с тем же идентификатором, запустите обработку дедлайнов и проверьте получателя в Redis. Проверьте область диалога в MongoDB. Повтор не должен создавать дополнительную запись или отправку.
6. Сохраните результаты без токенов, паролей и клиентских данных в [протоколе](../migrations/monolith/documentation.md). До завершения проверки сохраните исходные базы и возможность [возврата](../migrations/monolith/cutover.md).
