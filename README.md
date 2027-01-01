# Sellevate

Sellevate помогает отделам продаж отрабатывать разговоры с покупателями. Менеджер проходит уроки, разбирает ошибки и тренируется на карточках компаний. Руководитель назначает практику и следит за результатами команды. Администратор платформы управляет организациями и библиотекой контента.

Сервер `Sellevate.Api` объединяет [девять модулей](docs/modules/README.md) в одном процессе ASP.NET Core. У них одна база PostgreSQL с семью предметными схемами. Диалоги и чаты остаются в MongoDB, уведомления и аналитика используют два экземпляра Redis, файлы хранятся в MinIO.

## Переход с семи баз

**Для действующей установки начните с [плана перехода](docs/migrations/monolith/README.md) и [порядка переключения](docs/migrations/monolith/cutover.md).** Сначала пройдите процедуру на независимой копии. [Скрипт переноса](scripts/migrate-services-to-monolith.sh) работает с прежним проектом Compose, сохраняет полные архивы и копирует данные в новую базу. [Сверка копии](docs/migrations/monolith/database.md) предшествует миграциям EF и [выдаче прав](docs/migrations/monolith/access.md). Скрипт не переключает трафик. Сохраните исходные базы, тома, ключ JWT и конфигурацию установки. После первой новой записи возврат к прежним базам требует отдельной сверки изменений.

## Новый локальный стенд

Для пустого стенда понадобятся Docker, Compose v2 с поддержкой `!override` и `up --wait`, а также Python 3.9 или новее. Из корня репозитория подготовьте настройки.

```sh
test -f .env || cp .env.example .env
```

В `.env` замените `CHANGE_ME`, укажите данные первого администратора (`SUPERADMIN_*`) и случайный `JWT_KEY` длиной не менее 32 байт. При `OPENAI_PROVIDER=OPENAI_CODEX` задайте `INTERNAL_SERVICE_SECRET` и настройте [авторизацию Codex](infra/README.md#авторизация-codex). Для почты, внешнего входа и платных моделей понадобятся учётные данные провайдеров.

```sh
docker compose --env-file .env -f compose.yaml -f docker-compose.local.yml config --quiet
scripts/docker-local-up.sh --initialize
```

Проверьте [готовность API](http://localhost:5001/readyz) и откройте [интерфейс](http://localhost:3000). На новой установке администратор загружает упражнения курса «Обучение by Sellevate» через `/admin/import` по [инструкции](docs/product/content.md). В курсе четыре блока по пять уроков.

Команда `scripts/docker-local-down.sh` останавливает стенд с сохранением томов. Для повторного запуска используйте `scripts/docker-local-up.sh`. Параметр `--initialize` разрешён только при создании пустого стенда. Другие режимы запуска описаны в [руководстве по эксплуатации](infra/README.md).

## Демонстрация для встречи

[Локальное демо](docs/demo/README.md) открывается на [127.0.0.1:4178](http://127.0.0.1:4178/) и использует три вымышленные компании. На подготовленной машине запустите [start-demo.command](scripts/start-demo.command) или выполните `npm run demo` из `frontend/` после установки зависимостей. Для показа есть [инструкция ведущего](docs/demo/meeting.md).

## Разработка

| Каталог | Содержимое |
| --- | --- |
| [frontend](frontend) | Клиент Next.js, компоненты, демо и тесты Vitest |
| [backend](backend) | [Хост API](backend/host/Sellevate.Api), [модули](backend/modules), [общие контракты](backend/building-blocks/BuildingBlocks/Contracts) и [адаптер Codex](backend/adapters/Codex) |
| [tests/backend](tests/backend) | Проверки HTTP, прикладной логики, изоляции данных, переноса и запуска |
| [infra](infra/README.md) | Compose, Helm, наблюдаемость и эксплуатация |
| [docs](docs/README.md) | Сценарии, архитектура, контракты, решения, интеграции и приёмка |

Перед изменением кода прочитайте [правила проекта](AGENTS.md), [архитектуру](docs/architecture.md) и [порядок работы с Git](docs/git/README.md).
