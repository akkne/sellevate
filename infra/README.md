# Запуск и эксплуатация Sellevate

[Compose](../compose.yaml) запускает клиент, единый процесс `api` с девятью модулями и при необходимости адаптер `codex`. Семь схем находятся в новой базе PostgreSQL 17. Диалоги и чаты остаются в MongoDB 8, данные Redis, analytics-redis и файлы MinIO сохраняют прежние хранилища. Разовое задание `migrate` использует образ API. Схемы обновляются до старта приложения.

## Локальная разработка

Для отдельной чистой установки подготовьте `.env` по [примеру](../.env.example), локальные ключи и `frontend/.env.production`. Выполняйте команды из корня проекта. В локальных профилях API работает с правами владельца. Используйте изолированный проект Compose и собственные локальные данные.

| Режим | Первый запуск на пустой базе | Следующие запуски | Остановка |
| --- | --- | --- | --- |
| [Все процессы в Docker](../docker-compose.local.yml) | `scripts/docker-local-up.sh --initialize` | `scripts/docker-local-up.sh` | `scripts/docker-local-down.sh` |
| [Хранилища в Docker](../docker-compose.infra.yml), приложения на хосте | `scripts/dev-up.sh --initialize` | `scripts/dev-up.sh` | `scripts/dev-down.sh` |

Для новой локальной установки скрипты собирают `sellevate-local/minio:2025-09-07` из [закреплённой ревизии MinIO](site/minio.Dockerfile). Первый запуск требует доступа к GitHub, образам Go и Alpine и зависимостям Go. При работе напрямую через Compose предварительно выполните `docker build -f infra/site/minio.Dockerfile -t sellevate-local/minio:2025-09-07 infra/site`. На действующей установке сохраните используемый образ через `MONOLITH_MINIO_IMAGE` и прежний том. Для существующего профиля сайта используется собственный образ. Сборка не меняет владельца файлов в подключённых томах.

Параметр `--initialize` разрешает создание и наполнение новой локальной базы. После переноса существующих данных он запрещён. Для запуска на хосте установите .NET SDK 9, Node.js 22 и выполните `npm ci` в `frontend/`. Для отдельных терминалов доступны [хранилища](../scripts/dev-infra.sh), [API](../scripts/dev-api.sh), [клиент](../scripts/dev-frontend.sh) и [Codex](../scripts/dev-codex.sh). При остановленном API примените EF через `scripts/dev-api.sh --migrate-only`.

Проверьте [клиент](http://localhost:3000), [состояние процесса](http://localhost:5001/healthz) и [готовность API](http://localhost:5001/readyz). Локальный порт API по умолчанию 5001, в серверной конфигурации 5000 на loopback.

## Авторизация Codex

В режиме `OPENAI_PROVIDER=OPENAI_CODEX` контейнер `codex` использует собственную учётную запись. Задайте `INTERNAL_SERVICE_SECRET` в `.env`. Для входа по подписке выполните команду в каталоге проекта и завершите вход в браузере под аккаунтом с доступом к выбранной модели.

```sh
docker compose run --rm --build --entrypoint codex codex login --device-auth
```

Compose сохраняет авторизацию в томе `codex_home`. Для входа по ключу заполните `CODEX_API_KEY` в `.env`. При запуске на хосте установите Codex CLI 0.172.0, выполните `codex login`, запустите [адаптер](../scripts/dev-codex.sh) и [API](../scripts/dev-api.sh) в отдельных терминалах. По умолчанию адаптер слушает `127.0.0.1:5010`.

`CODEX_MODEL`, `CODEX_REASONING_EFFORT`, `CODEX_TIMEOUT_SECONDS` и `CODEX_EXECUTABLE` управляют запуском. Чтобы использовать HTTP, укажите `OPENAI_PROVIDER=OpenAi` или `F5Ai`, заполните `OPENAI_API_KEY`, `OPENAI_BASE_URL` и параметры моделей. При F5Ai используйте локальное распознавание или отдельный `WHISPER_API_KEY` для облачного Whisper. Для отключения адаптера при работе через HTTP задайте `CODEX_REPLICAS=0`. После изменения [окружения](../.env.example) пересоздайте затронутые контейнеры.

## Переход действующей установки

Перед первой активацией отключите автоматическую выкладку. Сохраните прежний checkout, `.env`, `JWT_KEY`, `POSTGRES_DB`, `COMPOSE_PROJECT_NAME`, данные авторизации, сертификаты и резервные копии хранилищ. Подробный порядок и критерии остановки даёт [инструкция переключения](../docs/migrations/monolith/cutover.md).

1. Закройте запись и сохраните старую конфигурацию Compose для [копирования семи баз в новую и повторной сверки](../docs/migrations/monolith/database.md). Используйте `scripts/migrate-services-to-monolith.sh`. Каталог переноса с резервными копиями и проверками сохраните вне репозитория. Сверьте `SELLEVATE_MONOLITH_DB` с `--target`, по умолчанию это `sellevate_monolith`. Не удаляйте исходные базы и прежние тома.
2. Для нового выпуска используйте [основной Compose](../compose.yaml) с [серверным профилем](../docker-compose.prod.yml). Сверьте монтирования по `docker inspect`. Нужны существующие внешние тома `<проект>_postgres_data`, `<проект>_mongo_data`, `<проект>_redis_data`, `<проект>_analytics_redis_data` и `<проект>_minio_data`. Для нестандартных имён задайте `MONOLITH_POSTGRES_VOLUME`, `MONOLITH_MONGO_VOLUME`, `MONOLITH_REDIS_VOLUME`, `MONOLITH_ANALYTICS_REDIS_VOLUME` и `MONOLITH_MINIO_VOLUME`. Запускайте только один набор процессов на этих томах.
3. [Проверьте конфигурацию и подготовьте роли](../docs/migrations/monolith/access.md). До `scripts/prepare-monolith-access.sh --migrate --from-transfer "$RUN"` укажите `SELLEVATE_REVISION`, равную проверенному SHA, и соберите `docker compose build api`. Только после успешного обновления схем выполните `scripts/prepare-monolith-access.sh --apply --from-transfer "$RUN"` с каталогом проверенного запуска, затем `scripts/tenancy-verify.sh --check-data` для проверки прав, политик, индексов и связей организаций. API использует раздельные роли запросов и системных задач. Роль владельца остаётся у задания миграции.
4. После проверки данных и решения о переключении выполните `scripts/deploy-prod.sh --activate --checked-revision "$SELLEVATE_REVISION" --from-transfer "$RUN"`. `$RUN` указывает на каталог с исходными архивами и `verified.json`. При первой активации повторно проверяются контрольные суммы, отсутствие записи и принадлежность строк организациям. С момента запуска API фоновые задания уже могут писать в новую базу. При сбое сохраните запрет трафика и оцените новые записи перед возвратом к прежней установке. Автоматический откат к семи базам опасен потерей изменений.

Для отдельной проверки только хранилищ есть [самостоятельный Compose](../docker-compose.monolith.yml) и [его профиль сайта](../docker-compose.monolith.site.yml). Используйте их отдельно от конфигурации приложений. Никогда не запускайте два экземпляра PostgreSQL на одном томе.

## Последующие обновления

Traefik выпускает TLS для настроенных доменов через порты 80/443. Задайте домен, адрес ACME и направьте DNS на сервер. В [скрипте выкладки](../scripts/deploy-prod.sh) можно выбрать `api`, `frontend` и включённый `codex`. При изменении серверного модуля обновляется весь `api`. Для обновления API скрипт останавливает трафик, применяет EF и проверяет права перед запуском. Проверьте публичные `/healthz`, `/readyz` и изменённый пользовательский сценарий.

Выкладка из Actions требует `DEPLOY_PRODUCTION=true`, секретов `DEPLOY_HOST`, `DEPLOY_USER`, `DEPLOY_KEY`, `DEPLOY_KNOWN_HOSTS` окружения `production` и созданной первой активацией отметки `.local-run/monolith-active.json`. После проверки SHA обновляется ветка `main` в `~/sellevate` в режиме fast-forward. Не создавайте отметку вручную.

### Профиль работающего сайта

В серверном `.env` переменная `COMPOSE_FILE` выбирает версионируемую конфигурацию установки.

```dotenv
COMPOSE_FILE=compose.yaml:docker-compose.prod.yml:docker-compose.site.yml
TTS_PROVIDER=fish
CODEX_STREAMING_MODEL=gpt-6.2-sol
WHISPER_SELF_HOSTED=true
WHISPER_MODEL=base
WHISPER_API_URL=http://whisper:15011/v1/audio/transcriptions
```

Задайте `FISH_AUDIO_API_KEY` на сервере. [Профиль сайта](../docker-compose.site.yml) сохраняет хранилища и ограничения памяти установки, исполняемый файл Codex в `/opt/sellevate-codex/bin/codex` и его авторизацию в `/var/lib/sellevate-codex`. Используемая версия CLI — 0.172.0. На новом хосте подготовьте эти каталоги, модель Whisper и два инфраструктурных образа. Существующему серверу они уже доступны.

```sh
docker build -f infra/site/minio.Dockerfile -t sellevate-live/minio:2025-09-07 infra/site
docker build -f infra/site/whisper.Dockerfile -t sellevate-live/whisper:20261204 infra/site
```

Сервер Whisper читает многоязычную модель `ggml-base.bin` по пути `WHISPER_MODEL_FILE`. По умолчанию это `.local-run/release/ggml-base.bin` из существующей установки. SHA-256 файла — `60ed5bc3dd14eea856493d334349b405782ddcaf0028d4b5df4088345fba2efe`. Для установки на новом хосте скачайте [модель](https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-base.bin) и сверьте хеш.

## Наблюдаемость

[Prometheus](prometheus) каждые 15 секунд собирает `/metrics` с одной цели `job="sellevate-api"`. В сети Compose адрес `api:9091`. На хосте разработки используется `host.docker.internal:9091` через [локальную конфигурацию](prometheus/prometheus.local.yml). По умолчанию API хоста слушает метрики на `localhost`. Если Docker не видит этот адрес, в доверенной изолированной сети запустите `LOCAL_METRICS_HOSTNAME=+ scripts/dev-up.sh` с доступом к 9091 только для локального Prometheus. Символ `+` расширяет привязку на все интерфейсы. Оставьте порт закрытым из внешней сети. Адаптер Codex предоставляет только проверки `/healthz` и `/readyz`.

На [странице целей](http://localhost:9090/targets) проверьте состояние `UP`. Отдельно проверьте `/readyz`, включая доступ API к PostgreSQL, MongoDB и обоим Redis. Состояние `UP` подтверждает только сбор метрик. [Loki](loki) принимает события API с меткой `service="sellevate-api"`. Не открывайте его HTTP-порт в интернет. В [общем журнале API](../backend/host/Sellevate.Api/ApiLogging.cs) поле `RequestPath` содержит шаблон маршрута или `unmatched`. При ошибке Identity используйте имя операции, тип исключения, код статуса и идентификатор запроса. Для диагностики не запрашивайте у клиента ссылку приглашения целиком. Проверьте правила записи URL на внешних прокси и сроки хранения старых журналов отдельно.

[Grafana](http://localhost:3001) загружает [панели](grafana/dashboards) в папку Sellevate. Обзор показывает запросы HTTP и журнал. Панель состояния API отслеживает готовность, процесс, вызовы обработчиков и сообщения фоновых задач. Счётчик `sellevate_module_events_total` учитывает попытки вызова, включая повторные и откатившиеся транзакции. Проверьте у почтового провайдера неподтверждённые отправки до повторной попытки. Пустая панель может означать отсутствие зарегистрированных событий или недоступность источника. Продуктовая аналитика и расход ИИ агрегируются по всей платформе.

Профили API, разового задания и Codex для Kubernetes описаны в [инструкции Helm](helm/README.md).
