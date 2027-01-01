# Sellevate в Kubernetes

[Чарт](sellevate-service) описывает сервер приложений. Клиент, внешний Ingress, хранилища и мониторинг подготавливает оператор. Профили используют один namespace и внутренние имена служб. Для каждого профиля нужен отдельный релиз без старых значений `--reuse-values`. Репозитории образов в [values](values) служат примерами. Укажите доступные в вашей установке образы и проверенный тег сборки.

| Профиль | Ресурсы | Доступ |
| --- | --- | --- |
| [api](values/api.yaml) | Deployment, Service `api` | HTTP на `api:80` ведёт к порту 8080. [Prometheus](../prometheus/prometheus.yml) читает `api:9091/metrics` внутри сети |
| [migrate](values/migrate.yaml) | Отдельный Job с аргументом `--migrate-only` | Тот же образ API, две настройки из отдельного Secret владельца целевой БД. Нет HTTP, фоновых задач и автоматических повторов |
| [codex](values/codex.yaml) | Deployment, Service `codex`, NetworkPolicy | Только при использовании Codex CLI. Вход на `codex:8080` разрешён от подов `api` в том же namespace при поддержке NetworkPolicy сетевым плагином |

В Ingress направляйте только HTTP на порт `80` API. Ограничьте доступ к порту метрик средствами сети установки. Для Codex сохраните имя API `api` и метку `app.kubernetes.io/component=api`. Проверьте остальные политики namespace, которые могут расширить доступ. Для HTTP и Codex `/healthz` проверяет запуск процесса, `/readyz` управляет допуском трафика. У Codex отдельного порта метрик нет.

## Конфигурация и роли

Создайте ConfigMap и Secret вне чарта. В Git и команде Helm храните только ссылки на них. Ключи соответствуют [переменным контейнеров](../../compose.yaml), включая двойные подчёркивания. Для подключения к одной новой PostgreSQL используйте [отдельные роли](../../docs/migrations/monolith/access.md) и одну цель с семью схемами.

* В `api-config` задайте `Frontend__Url`, `OpenAI__Provider`, настройки модулей, адреса MongoDB с прежним `Mongo__DatabaseName`, Redis и analytics-redis, бакеты и адреса MinIO. Значения по умолчанию для `Logging__Loki__Url` и `CodexService__BaseUrl` равны `http://loki:3100` и `http://codex:8080/`. Переносите строки подключения с паролями в Secret.
* В `api-secrets` поместите `ConnectionStrings__Postgres` и `ConnectionStrings__PostgresPassword` для запросов с RLS, `ConnectionStrings__PostgresSystem` и `ConnectionStrings__PostgresSystemPassword` для системной роли. Задайте прежний `Jwt__Key`, ключи объектного хранилища, подключённых провайдеров и почты. Исключите ключи владельца и `ConnectionStrings__PostgresMigrations`. API требует ограниченные права и запускается с выключенными созданием, миграцией и наполнением БД.
* В `api-migrations` нужны только `ConnectionStrings__Postgres` и `ConnectionStrings__PostgresPassword` владельца целевой БД. Доступ к этому Secret выдаётся заданию миграции. Не подключайте его через `envFromSecret` приложения.
* В `codex-config` задайте параметры `Codex__*`. В `codex-secrets` поместите `CODEX_API_KEY` и тот же `InternalAuth__ServiceSecret`, что в `api-secrets`. Профиль рассчитан на авторизацию по ключу.

## Проверка без кластера

Выполните из корня проекта с SHA проверенной сборки.

```sh
cd infra/helm
REV=$(git rev-parse HEAD)
for profile in api codex migrate; do
  helm lint --strict ./sellevate-service -f "values/$profile.yaml" --set-string image.tag="$REV"
done
helm template api ./sellevate-service -f values/api.yaml --set-string image.tag="$REV"
helm template migrate-"$REV" ./sellevate-service \
  -f values/api.yaml -f values/migrate.yaml --set-string image.tag="$REV"
helm template codex ./sellevate-service -f values/codex.yaml --set-string image.tag="$REV"
```

## Порядок обновления

1. Сохраните резервные копии, закройте трафик и остановите все процессы записи. Для первого перехода сначала выполните [копирование и проверку семи баз](../../docs/migrations/monolith/database.md). Скрипт переноса предназначен для прежней установки Compose. Job применяет только миграции EF к уже подготовленной новой базе.
2. Убедитесь, что предыдущий API остановлен (`replicaCount=0`). Запустите отдельный Job с уникальным именем для ревизии и тем же образом, что у нового API. Дождитесь успешного завершения. При ошибке сохраните журнал и проверьте состояние каждой схемы до повторного запуска.
3. Выдайте и проверьте права на новые объекты для обеих рабочих ролей. Восстановите одну реплику API. Стратегия `Recreate` исключает наложение двух ревизий при обычном обновлении Deployment. На время проверки можно задать `backgroundJobsEnabled=false`, сохраняя блокировку входящего трафика.
4. Перед разрешением записи решите, можно ли завершать переход. Фоновые задачи включены по умолчанию и могут менять данные до открытия Ingress. Проверьте `/readyz`, доступность метрик и пользовательские сценарии. После начала записи учитывайте новые данные при [возврате на прежнюю версию](../../docs/migrations/monolith/cutover.md).
