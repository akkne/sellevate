"""Deploy only an explicitly activated one-database installation."""
from __future__ import annotations

import argparse
import json
import os
import re
import sys
import tempfile
from contextlib import ExitStack
from pathlib import Path

from scripts.monolith_migration.commands import MigrationError
from scripts.monolith_migration.migration import locked_run, verified_run

from .compose import ACTIVE, ROOT, SOURCE_DATABASES, STORES, DeploymentError, Stack, exclusive_run, execute, probe

MARKER_KIND = "sellevate.monolith.active.v1"
ACCESS = str(ROOT / "scripts" / "prepare-monolith-access.sh")
TENANCY = str(ROOT / "scripts" / "tenancy-verify.sh")


def active_installation():
    if ACTIVE.is_symlink() or ACTIVE.parent.is_symlink():
        raise DeploymentError("Недопустимая ссылка на маркер установки.")
    if not ACTIVE.exists():
        return None
    data = json.loads(ACTIVE.read_text())
    if not isinstance(data, dict) or data.get("kind") != MARKER_KIND:
        raise DeploymentError("Неверный маркер установки. Проверьте конфигурацию сервера.")
    return data


def record_activation(installation):
    ACTIVE.parent.mkdir(mode=0o700, exist_ok=True)
    with tempfile.NamedTemporaryFile(dir=ACTIVE.parent, mode="w") as marker:
        json.dump(installation, marker, sort_keys=True)
        marker.flush()
        os.fsync(marker.fileno())
        # Atomically publish without ever replacing another installation's marker.
        os.link(marker.name, ACTIVE)
        directory = os.open(ACTIVE.parent, os.O_RDONLY | os.O_DIRECTORY)
        try:
            os.fsync(directory)
        finally:
            os.close(directory)


def clean_revision(expected=None):
    head = execute("git", "rev-parse", "HEAD", capture=True)
    if not re.fullmatch(r"[a-f0-9]{40}(?:[a-f0-9]{24})?", head) or (expected is not None and head != expected):
        raise DeploymentError("Ревизия приложения отличается от проверенного коммита.")
    execute("git", "diff", "--quiet", "HEAD", "--")
    if execute("git", "ls-files", "--others", "--exclude-standard", "--",
               "backend", "frontend", "scripts", "infra", capture=True):
        raise DeploymentError("Обнаружены незарегистрированные файлы сборки.")
    return head


def inspect_installation(stack):
    """Match both the declared and the mounted storage, not merely a database name."""
    services = stack.services
    if "traefik" not in services or stack.api["Database__RequireRestrictedRole"] != "true":
        raise DeploymentError("В COMPOSE_FILE требуются compose.yaml и docker-compose.prod.yml.")
    if str(stack.api.get("BackgroundJobs__Enabled")).strip().lower() != "true":
        raise DeploymentError("Для рабочего выпуска включите MONOLITH_BACKGROUND_JOBS_ENABLED=true.")
    for name in ("api", "migrate"):
        environment = services[name]["environment"]
        if any(environment.get("Database__" + flag, "false") != "false"
               for flag in ("Initialize", "AllowCreate", "Seed")):
            raise DeploymentError("В рабочей конфигурации запрещено автоматическое создание и заполнение.")
    if (services["migrate"]["image"] != services["api"]["image"]
            or services["migrate"]["command"] != ["--migrate-only"]):
        raise DeploymentError("Для API и миграций нужен один образ с отдельной командой мигратора.")
    expected = f"Host=postgres;Port=5432;Database={stack.database};Username={stack.owner}"
    if services["migrate"]["environment"].get("ConnectionStrings__Postgres") != expected:
        raise DeploymentError("Мигратор и выбранная база PostgreSQL не совпадают.")

    endpoint = services["frontend"]["environment"]["NEXT_PUBLIC_API_URL"]
    match = re.fullmatch(r"https://api\.([a-zA-Z0-9.-]+)", endpoint)
    if not match:
        raise DeploymentError("Проверьте домен и HTTPS для рабочего API.")

    volumes = {}
    for name, target in STORES.items():
        container = stack.running_container(name)
        configured = [v for v in services[name]["volumes"] if v["target"] == target]
        if len(configured) != 1 or configured[0]["type"] != "volume":
            raise DeploymentError(f"Для {name} нужен существующий том.")
        volume = stack.config["volumes"][configured[0]["source"]]
        mounts = json.loads(stack.docker("inspect", "--format", "{{json .Mounts}}", container, capture=True))
        mounted = [m.get("Name") for m in mounts if m["Destination"] == target and m["Type"] == "volume"]
        if not volume.get("external") or mounted != [volume["name"]]:
            raise DeploymentError(f"Конфигурация тома {name} не совпадает с работающим контейнером.")
        created = stack.docker("volume", "inspect", "--format", "{{.CreatedAt}}", volume["name"], capture=True)
        volumes[name] = {"name": volume["name"], "created": created}
    if len({v["name"] for v in volumes.values()}) != len(STORES):
        raise DeploymentError("Для пяти хранилищ требуются отдельные тома.")

    identity = postgres(stack, """
        SELECT system_identifier, oid FROM pg_control_system(), pg_database
        WHERE datname=current_database() AND current_setting('server_version_num')::int / 10000 = 17;
    """)
    if not re.fullmatch(r"[0-9]+\|[0-9]+", identity):
        raise DeploymentError("Не удалось подтвердить кластер и базу PostgreSQL 17.")
    return {"kind": MARKER_KIND, "project": stack.project, "database": stack.database, "owner": stack.owner,
            "cluster_and_database_oid": identity, "volumes": volumes, "domain": match[1]}


def postgres(stack, query):
    return stack.compose("exec", "-T", "postgres", "sh", "-ec",
                         'export PGHOST=/var/run/postgresql PGPASSWORD="$POSTGRES_PASSWORD" '
                         'PGOPTIONS="-c default_transaction_read_only=on -c statement_timeout=15000 '
                         '-c search_path=pg_catalog -c TimeZone=UTC"; exec "$@"',
                         "sh", "psql", "-XAtq", "-v", "ON_ERROR_STOP=1", "-U", stack.owner, "-d",
                         stack.database, input_text=query, capture=True)


def check_freeze(stack, previous=None, *, api_started=False):
    """Detect writers outside Compose and short-lived changes during activation.

    The operator's write freeze must outlive the release. Never alter legacy database access here.
    """
    # Only compiled database names go into SQL. Once the API starts its workers can legitimately
    # change the new database, but none of the seven sources may become active again.
    names = [f"'{name}'" for name in SOURCE_DATABASES]
    if not api_started:
        names.append("current_database()")
    status = json.loads(postgres(stack, f"""
        WITH watched AS (
            SELECT datname, datid, tup_inserted, tup_updated, tup_deleted, stats_reset
            FROM pg_stat_database WHERE datname IN ({', '.join(names)})
        )
        SELECT json_build_object(
            'seed', (SELECT "SeedState" FROM learning."__MonolithActivation" WHERE "Id"=1),
            'tracking', current_setting('track_counts')::boolean,
            'clients', EXISTS (SELECT FROM pg_stat_activity WHERE datid IN (SELECT datid FROM watched)
                               AND pid<>pg_backend_pid()
                               AND backend_type IN ('client backend', 'logical replication worker')),
            'prepared', EXISTS (SELECT FROM pg_prepared_xacts WHERE database IN (SELECT datname FROM watched)),
            'writes', (SELECT coalesce(json_object_agg(datname, json_build_array(
                         datid, tup_inserted, tup_updated, tup_deleted, stats_reset)), '{{}}'::json) FROM watched));
    """))
    if status["clients"] is not False or status["prepared"] is not False:
        raise DeploymentError("В проверяемых базах ещё есть клиенты или подготовленные транзакции. "
                              "Проверьте также процессы вне Compose.")
    writes = status["writes"]
    expected = set(SOURCE_DATABASES) if status["seed"] == "imported" else set()
    if not api_started:
        expected.add(stack.database)
    if (status["tracking"] is not True or status["seed"] not in ("imported", "complete")
            or not isinstance(writes, dict) or not expected.issubset(writes)):
        raise DeploymentError("Не удалось подтвердить состав баз и статистику записи PostgreSQL.")
    if previous is not None:
        frozen = {name: counts for name, counts in previous["writes"].items()
                  if not api_started or name != stack.database}
        if status["seed"] != previous["seed"] or writes != frozen:
            raise DeploymentError("При переключении изменились базы или их статистика записи. Повторите сверку.")
    return status


def confirm_transfer(locks, folder, installation, frozen):
    """Keep the original verified backup locked until activation finishes."""
    if frozen["seed"] == "complete":
        if folder is not None:
            raise DeploymentError("Для чистой установки параметр --from-transfer недопустим.")
        return
    if folder is None:
        raise DeploymentError("Для активации перенесённой базы укажите --from-transfer КАТАЛОГ.")

    try:
        folder = Path(folder).expanduser()
        locks.enter_context(locked_run(folder))
        receipt = verified_run(folder)
    except MigrationError as error:
        raise DeploymentError(f"Не удалось подтвердить перенос. {error}") from error
    except (OSError, ValueError, KeyError, TypeError, AttributeError, RuntimeError) as error:
        raise DeploymentError("Проверьте каталог переноса, квитанцию verified.json, опись и архивы.") from error

    system, oid = installation["cluster_and_database_oid"].split("|")
    if (receipt["target"] != installation["database"] or receipt["system"] != system
            or receipt["database_oid"] != oid):
        raise DeploymentError("Квитанция относится к другому кластеру, имени или OID целевой базы.")
    # The transfer receipt predates the new API. Its source counters omit the database OID,
    # whereas subsequent in-process snapshots also detect a recreated database.
    counters = {name: frozen["writes"][name][1:] for name in SOURCE_DATABASES}
    if counters != receipt["source_writes"]:
        raise DeploymentError("После сверки переноса изменились исходные базы или статистика записи. "
                              "Не открывайте трафик. Проверьте прежних писателей и подготовьте новую копию.")


def check_images(stack, revision, selected):
    for service in selected:
        image = stack.services[service]["image"]
        label = stack.docker("image", "inspect", "--format",
                             '{{index .Config.Labels "org.opencontainers.image.revision"}}', image, capture=True)
        if label != revision:
            raise DeploymentError(f"У образа {service} нет метки проверенной ревизии.")


def deploy(args):
    with ExitStack() as locks:
        deploy_checked(args, locks)


def deploy_checked(args, locks):
    previous = active_installation()
    if args.activate:
        if previous is not None or not args.checked_revision or args.services:
            raise DeploymentError("Для первого запуска используйте --activate --checked-revision SHA без списка служб.")
    elif args.from_transfer is not None:
        raise DeploymentError("--from-transfer допустим только при первой активации перенесённой базы.")
    elif previous is None:
        raise DeploymentError("Установка ещё не переключена. Пройдите docs/migrations/monolith/cutover.md.")

    revision = clean_revision(args.checked_revision)
    stack = Stack(revision=revision)
    stack.ensure_stopped(("api", "traefik") if args.activate else ())
    stack.check_application()
    installation = inspect_installation(stack)
    if previous is not None and previous != installation:
        raise DeploymentError("Изменились проект, домен, хранилища или идентификатор базы. Обновление запрещено.")
    execute(ACCESS, "--check-existing", env=stack.env)

    applications = ["codex", "api", "frontend"] if stack.codex else ["api", "frontend"]
    if set(args.services) - set(applications):
        raise DeploymentError("Частичная выкладка доступна только для активных приложений.")
    selected = [s for s in applications if not args.services or s in args.services]
    if not args.checked_revision:
        execute("git", "pull", "--ff-only")
        new_revision = clean_revision()
        if new_revision != revision:
            script = str(ROOT / "scripts" / "deploy-prod.sh")
            os.execv(script, [script, "--checked-revision", new_revision, *args.services])

    if args.activate:
        frozen = check_freeze(stack)
        confirm_transfer(locks, args.from_transfer, installation, frozen)
        execute(TENANCY, "--check-data", env=stack.env)
    elif "api" not in selected:
        execute(ACCESS, "--verify", env=stack.env)
    if not args.activate:
        stack.env.setdefault("COMPOSE_PARALLEL_LIMIT", "1")
        stack.compose("build", *selected)
    check_images(stack, revision, selected)
    clean_revision(revision)
    # A long build must not turn a changed .env into a release to a different target.
    current = Stack(revision=revision)
    if current.config != stack.config or installation != inspect_installation(current):
        raise DeploymentError("Установка или конфигурация изменилась во время сборки.")
    stack.ensure_stopped(("api", "traefik") if args.activate else ())

    updating_api = "api" in selected
    if updating_api and not args.activate:
        stack.compose("stop", "traefik")
        stack.compose("stop", "--timeout", "120", "api")
        if postgres(stack, """
            SELECT NOT EXISTS (SELECT FROM pg_stat_activity WHERE datname=current_database()
                               AND backend_type='client backend' AND pid<>pg_backend_pid())
               AND NOT EXISTS (SELECT FROM pg_prepared_xacts WHERE database=current_database());
        """) != "t":
            raise DeploymentError("К базе ещё подключены клиенты или остались подготовленные транзакции.")
        stack.migrate()
        execute(ACCESS, "--refresh", env=stack.env)
        execute(TENANCY, env=stack.env)

    if args.activate:
        check_freeze(stack, frozen)
        stack.up("loki", "prometheus", "grafana")
        if "whisper" in stack.services:
            stack.up("whisper")
    if "codex" in selected:
        stack.up("codex")
    if args.activate:
        stack.ensure_stopped(("api", "traefik"))
        check_freeze(stack, frozen)
        print("С запуска API фоновые задания могут записывать данные даже при закрытом Traefik. "
              "Возврат к прежним базам без сверки и обратного переноса может привести к потере данных.",
              flush=True)
    opening_ingress = False
    try:
        if updating_api:
            stack.up("api")
        stack.check_api()
        if "frontend" in selected:
            stack.up("frontend")
        probe("127.0.0.1", stack.port("frontend", 3000), "/")
        if args.activate:
            stack.ensure_stopped(("traefik",))
            check_freeze(stack, frozen, api_started=True)
        if updating_api:
            opening_ingress = True
            stack.up("traefik")
        for path in ("/healthz", "/readyz"):
            probe("api." + installation["domain"], 443, path, public=True)
        probe(installation["domain"], 443, "/", public=True)
        if args.activate:
            record_activation(installation)
    except (Exception, KeyboardInterrupt):
        try:
            if opening_ingress:
                stack.compose("stop", "traefik")
        finally:
            # A failed first activation must not leave the new writer running without a marker.
            if args.activate:
                stack.compose("stop", "--timeout", "120", "api")
        raise
    print(f"Проверена ревизия {revision} на {installation['domain']}. Обновлены {', '.join(selected)}.")


def main():
    parser = argparse.ArgumentParser(prog="scripts/deploy-prod.sh", description="Обновление монолита Sellevate",
                                     allow_abbrev=False)
    parser.add_argument("--activate", action="store_true", help="первый запуск после ручного переноса и проверки прав")
    parser.add_argument("--from-transfer", type=Path, metavar="КАТАЛОГ",
                        help="проверенный каталог переноса семи баз, только при их первой активации")
    parser.add_argument("--checked-revision", metavar="SHA", help="проверенный SHA текущей рабочей копии без git pull")
    parser.add_argument("services", nargs="*", metavar="APP", help="api, frontend, codex (по умолчанию все)")
    args = parser.parse_args()
    try:
        with exclusive_run():
            deploy(args)
    except (DeploymentError, OSError, KeyboardInterrupt) as error:
        print(f"Выкладка прервана. {error}", file=sys.stderr)
        return 1
    except (ValueError, KeyError, TypeError):
        print("Проверьте конфигурацию рабочего Compose и маркер установки.", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
