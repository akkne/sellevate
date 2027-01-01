# Что предстоит перенести

[План](README.md) · [Перенос PostgreSQL](database.md) · [Замена событий](events.md) · [Переключение и откат](cutover.md) · [Правила обновления](documentation.md)

Срез `main` на [0ea76acd](https://github.com/akkne/sellevate/commit/0ea76acd8020bc52ef19a7ee8040e9692979b7db), 1 января 2027 года. Цифры относятся к репозиторию. Перед переключением нужно отдельно сверить конфигурацию и ревизию установленной системы.

**Исходная проверка.** Локально прошли 1 568 серверных тестов в 13 проектах и 1 165 клиентских тестов. Генерация HTTP и DDL совпала с файлами в Git. Проверены сборки, линтеры, пять исходных конфигураций Compose и тесты демонстрации покупателя. Три исследовательских измерения AI с атрибутом `Explicit` в стандартный прогон не входят. Измерения под нагрузкой и переключение нового хоста ещё предстоят.

**Проверка переноса.** На временном PostgreSQL 17 применены 71 миграция EF и дополнительные тестовые данные. Проверены совпадение строк, политик, прав, последовательностей, перенос Hangfire и восстановление архива с outbox. В отдельном Docker-проекте с Kafka 3.8.1 проверены отказ при недоставленном событии, блокировка при сообщении в `.dlt` и запуск пяти хранилищ без Kafka. Клиентские данные и рабочая установка в тестах не использовались. [Автоматические проверки](../../../tests/backend/MonolithMigration) не заменяют репетицию на копии конкретной установки.

## HTTP и данные

В [конфигурации YARP](../../../backend/gateway/Gateway/appsettings.json) 94 правила и 9 кластеров. В [контрактах MVC](../../api-schema.md) 357 операций. Из них 337 доступны через шлюз с соответствующей политикой, 20 помечены межсервисным ключом. Внешняя операция может требовать авторизации. Единица подсчёта — сочетание метода и шаблона пути. Служебные проверки готовности, метрики, Swagger и изолированное демо считаются отдельно.

| Владелец и контракт | Правил YARP | Внешних операций | Внутренних | PostgreSQL, таблиц EF | Другие данные и зависимости |
| --- | ---: | ---: | ---: | --- | --- |
| [Analytics](../../contracts/http/analytics.md) | 1 | 2 | 0 | — | Отдельный `analytics-redis`, присутствие и метрики |
| [Company](../../contracts/http/company.md) | 2 | 26 | 0 | [company](../../contracts/database/company.sql), 5 | Организация и владелец, контакты, журнал, напоминания |
| [Identity](../../contracts/http/identity.md) | 15 | 37 | 3 | [identity](../../contracts/database/identity.sql), 11 | Redis, аватары MinIO, почта, членство, сессии |
| [Organization](../../contracts/http/organization.md) | 6 | 16 | 0 | [organization](../../contracts/database/organization.sql), 3 | Реестр организаций, профиль, заявки на демо, почта |
| [Social](../../contracts/http/social.md) | 5 | 43 | 0 | [social](../../contracts/database/social.sql), 8 | MongoDB, Redis, файлы MinIO, отдельная область личных чатов |
| [Notification](../../contracts/http/notification.md) | 2 | 7 | 0 | — | Redis хранит входящие, настройки и состояние доставки. Почта |
| [Gamification](../../contracts/http/gamification.md) | 8 | 25 | 0 | [gamification](../../contracts/database/gamification.sql), 14 | Redis, расписания и задания Hangfire |
| [Learning](../../contracts/http/learning.md) | 45 | 133 | 2 | [learning](../../contracts/database/learning.sql), 31 | Redis, версии курса, попытки, назначения, очередь генерации |
| [AI](../../contracts/http/ai.md) | 10 | 48 | 14 | [ai](../../contracts/database/ai.sql), 6 | MongoDB, Redis, квоты, голос, провайдеры |
| [Codex](../../contracts/http/codex.md) | 0 | 0 | 1 | — | Изолированный CLI, собственная авторизация и временный каталог |
| **Всего** | **94** | **337** | **20** | **7 баз, 78 таблиц** | Схемы Hangfire, объекты из SQL миграций и история EF в число таблиц моделей не входят |

Два случая нужно сохранить в тестах маршрутизации. Более точный `/profile/achievements` принадлежит Gamification, а общий `/profile` принадлежит Identity. Для `learning-admin-program-root` точный запрос `/admin/program` исторически даёт 404. [Текущая проверка](../../../tests/backend/RouteParity.Tests/ControllerGatewayRouteParityTests.cs) сравнивает префиксы. При переносе потребуется сравнить также метод, фактическое сопоставление маршрута, ограничения параметров, политику, формат тела и ответ.

## Чем заменить межсервисные вызовы

Владелец операции публикует контракт приложения. Адаптер вызывающего модуля превращает его локальные типы в параметры контракта и обратно. При частичном переносе остаётся прежний HTTP-адаптер. Выбор транспорта фиксируется до начала операции, повтор через второй транспорт после тайм-аута запрещён.

| Кто вызывает → кто исполняет | Текущая связь | Что проверить при замене |
| --- | --- | --- |
| Organization → Identity | [Выдача доступа](../../../backend/organization-service/Organization/Infrastructure/Identity), `POST /internal/organizations/{organizationId}/bootstrap-admin` | Сохранить [порядок фиксации заявки](../../../backend/organization-service/Organization/Features/DemoRequests/Services/Implementation/DemoRequestProvisioningService.cs). Вызывать Identity вне транзакции Organization, проверить приглашение первого администратора после повтора |
| Learning и Social → Identity | [Состав команды](../../../backend/learning-service/Learning/Infrastructure/Identity) и [доступ к чату](../../../backend/social-service/Social/Infrastructure/Identity), `GET /internal/memberships/active` | Отозванное членство, обе роли руководителя, действующие получатели назначения |
| Social → Identity | [Поиск человека](../../../backend/social-service/Social/Infrastructure/Identity/FriendDirectoryClient.cs), `GET /internal/memberships/friend-directory` | Различать организацию вызывающего и область хранения переписки. Межкомандный поиск только по [правилам точного ника](../../decisions/0069-cross-team-friends.md) |
| Company → AI | [Четыре клиента](../../../backend/company-service/Company/Infrastructure/Ai) для `/ai/companies/{briefing,parse-log,persona,readiness}` | Проверить владельца до запроса. Передать организацию, сохранить ошибку квоты, тайм-аут и учёт расходов |
| Learning → AI | [Клиенты обучения](../../../backend/learning-service/Learning/Infrastructure/Ai) для `/ai/evaluate`, `/ai/quota/preflight`, четырёх `/ai/content/*`, `/ai/chat`, `/ai/chat/text`, `/ai/chat/stream` и `/ai/tts` | Разделить проверку, генерацию, поток и речь. Сохранить отмену, лимиты, тип нагрузки и порядок фрагментов NDJSON на переходе |
| Learning → AI с JWT ученика | [Проверка соединения](../../../backend/learning-service/Learning/Infrastructure/Ai/ExerciseCallAccessClient.cs), `GET /dialog/voice/exercises/{sessionId}/calls/{connection}` | Это **внешний** маршрут, он остаётся клиенту. Локальный вызов проверяет того же пользователя, организацию, соединение и остаток времени |
| AI → Learning | [Контекст назначения и навык](../../../backend/ai-service/Ai/Infrastructure/Learning), `/internal/assignments/practice-context` и `/internal/skills/lookup` | Разрешать только контекст своего назначения. Разделить запросы чтения и команды AI, исключить рекурсию и циклы DI |
| AI → Codex | [Выбор транспорта](../../../backend/ai-service/Ai/Infrastructure/Http/PromptProviderClient.cs), `POST /internal/completions` | Оставить закрытый вызов по [решению 0062](../../decisions/0062-codex.md). Проверить ограничение времени, отмену, токены и отказ CLI |

После переноса из прикладного API должны исчезнуть 19 внутренних операций. Двадцатая принадлежит Codex. Публичный список нельзя получать механически по исключению `/internal/*`, поскольку 14 закрытых операций имеют префикс `/ai/`.

## События и задачи

В [реестре тем](../../../backend/building-blocks/BuildingBlocks/Eventing/Topics.cs) 30 имён без производных `.dlt`. На этой ревизии 14 классов наследуют [KafkaConsumerBackgroundService](../../../backend/building-blocks/BuildingBlocks/Messaging/KafkaConsumerBackgroundService.cs). Группа потребителей определяется `Kafka:ConsumerGroupId` соответствующего приложения. До финальной сверки сохранить действующие значения, смещения разделов и [ключи идемпотентности](../../../backend/building-blocks/BuildingBlocks/Idempotency/RedisIdempotencyStore.cs) вместе со сроком жизни. В [карте замены](events.md) описаны все 49 пар темы и группы, а также условия отключения брокера.

| Модуль | Кто читает события | Кто публикует и что ещё работает в фоне |
| --- | --- | --- |
| [Analytics](../../../backend/analytics-service/Analytics/Features) | `FunnelEventsConsumer` | Обновление метрик присутствия |
| [Company](../../../backend/company-service/Company/Features/Companies/FollowUpReminders) | — | Выборка напоминаний и прямая публикация `company.followup.due` |
| [Identity](../../../backend/identity-service/Identity/Eventing) | `OrganizationReplicaConsumer` | События пользователя через outbox, очистка кодов и refresh-токенов |
| [Organization](../../../backend/organization-service/Organization/Features) | — | Прямая публикация создания, обновления, приостановки и профиля организации |
| [Social](../../../backend/social-service/Social/Eventing) | `UserReplicaConsumer` | Прямая публикация заявок, ответов, прочтения и сообщений |
| [Notification](../../../backend/notification-service/Notification/Eventing) | `NotificationEventConsumer`, `UserReplicaConsumer` | Отложенные письма чата, предпочтения получателя и подавление дублей |
| [Gamification](../../../backend/gamification-service/Gamification/Eventing) | `UserReplicaConsumer`, `LearningEventsConsumer`, `DialogEvaluatedConsumer` | Награды и веса через outbox. Расписания [daily-streak-reset и weekly-league-closure](../../../backend/gamification-service/Gamification/Common/Constants/HangfireJobIdentifiers.cs) |
| [Learning](../../../backend/learning-service/Learning/Eventing) | `UserReplicaConsumer`, `OrganizationProfileConsumer`, `AssignmentThresholdConsumer` | Учебные события через outbox. Сроки и повторы назначений, генерация и адаптация |
| [AI](../../../backend/ai-service/Ai/Eventing) | `GamificationDialogWeightsConsumer`, `UserReplicaConsumer`, `OrganizationProfileConsumer` | Прямая публикация `dialog.evaluated` и прогрев соединений |

Таблица дополняет [реестр фоновых задач](../../operations/jobs.md). Отдельно учесть подготовку тем Kafka, запуск миграций, заполнение данных и создание бакетов при старте. Наличие Kafka само по себе не даёт атомарности с записью в БД. Для прямых публикаций проверить разрыв между фиксацией данных и отправкой, сверку пропущенных эффектов и допустимость повтора.

## Повторная сверка

Из корня репозитория запустить на нужной ревизии. Команды читают версионируемые контракты и сверяют пары «метод и путь» с OpenAPI. В [порядке проверки](documentation.md) описано, как сравнить их с текущим кодом.

```sh
python3 - <<'PY'
from collections import Counter
from pathlib import Path
import json

proxy = json.loads(Path("backend/gateway/Gateway/appsettings.json").read_text())["ReverseProxy"]
rules = Counter(route["ClusterId"] for route in proxy["Routes"].values())
print("Кластеры", len(proxy["Clusters"]))
print("Модуль, правила, внешние, внутренние, таблицы")
totals = Counter()
for path in sorted(Path("docs/contracts/http").glob("*.md")):
    paths = json.loads(path.with_suffix(".json").read_text())["paths"]
    methods = {"get", "post", "put", "patch", "delete", "head", "options", "trace"}
    expected = {(verb.upper(), url) for url, ops in paths.items() for verb in ops if verb in methods}
    rows = [line.split("|") for line in path.read_text().splitlines() if line.startswith("| ")]
    rows = [row for row in rows if row[1].strip().lower() in methods]
    actual = {(row[1].strip(), row[2].strip().strip("`")) for row in rows}
    assert actual == expected and len(rows) == len(expected) > 0, path
    private = sum("Межсервисный ключ" in row[3] for row in rows)
    sql = Path("docs/contracts/database", path.stem + ".sql")
    lines = sql.read_text(encoding="utf-8-sig").splitlines() if sql.exists() else []
    tables = sum(line.startswith("CREATE TABLE ") for line in lines)
    counts = dict(rules=rules[path.stem], external=len(rows) - private, internal=private, tables=tables)
    totals.update(counts)
    print(path.stem, *counts.values())
print("Итого", *totals.values())
PY
```
