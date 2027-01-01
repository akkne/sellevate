"""Первый DDL переноса, проверка и выдача прав к одной новой PostgreSQL через Compose."""
import argparse
from contextlib import ExitStack
import json
from pathlib import Path
import re
import subprocess
import sys

from scripts.monolith_migration.__main__ import project_lock
from scripts.monolith_migration.commands import MigrationError, ROOT
from scripts.monolith_migration.migration import locked_run
from scripts.monolith_migration.postgres import MODULES
from .project import Project, settings
from .transfer import POST_DDL, RECONCILE_SECONDS, transfer_receipt


HERE = Path(__file__).parent
PREFLIGHT = (HERE / "preflight.sql").read_text()


def models():
    """Only EF tables are granted. A transferred archive/backfill table stays private."""
    result = {}
    for schema, source in MODULES.items():
        folder = ROOT / "backend/modules" / schema.capitalize() / "Infrastructure/Data/Migrations"
        snapshots = list(folder.glob("*ModelSnapshot.cs"))
        if len(snapshots) != 1:
            raise MigrationError(f"Отсутствует однозначный снимок EF для {schema}.")
        model = snapshots[0].read_text(encoding="utf-8-sig")
        tables = re.findall(r'\.ToTable\("([a-zA-Z0-9_]+)", "' + schema + '"', model)
        history = sorted(migration for path in folder.glob("*.cs")
                         for migration in re.findall(r'\[Migration\("(\d{14}_[a-zA-Z0-9_]+)"\)\]',
                                                     path.read_text(encoding="utf-8-sig")))
        baseline = len(source["migrations"])
        if (not tables or len(tables) != model.count(".ToTable(") or "OutboxMessages" in tables
                or len(history) <= baseline or history[:baseline] != source["migrations"]
                or not history[baseline].endswith("_ModuleSchema") or len(history) != len(set(history))):
            raise MigrationError(f"Не удалось подтвердить модель или историю EF для {schema}.")
        result[schema] = {"tables": sorted(set(tables)), "migrations": history, "minimum": baseline + 1}
    return result


def preflight(configuration):
    value = json.dumps(configuration, separators=(",", ":")).replace("'", "''")
    commands = [
        "SET LOCAL search_path = pg_catalog, pg_temp; SET LOCAL standard_conforming_strings=on; "
        "SET LOCAL lock_timeout='10s'; SET LOCAL statement_timeout='60s'; SET LOCAL TimeZone='UTC'",
        f"SET LOCAL sellevate.access = '{value}'", PREFLIGHT,
    ]
    if not configuration["write"]:
        commands.insert(0, "SET TRANSACTION READ ONLY")
    return commands


def migrate(project, receipt):
    """Run only the host's DDL command. Opening CONNECT requires a separate post-DDL reconciliation."""
    system, oid = receipt["system"], receipt["database_oid"]
    if (receipt["target"] != project.database or not re.fullmatch(r"[1-9][0-9]{0,19}", system)
            or not re.fullmatch(r"[1-9][0-9]{0,9}", oid) or set(receipt["source_writes"]) != set(MODULES)):
        raise MigrationError("Проверьте имя базы, идентификаторы переноса и семь источников в квитанции.")
    project.query("owner", preflight({
        "mode": "migrate", "write": False, "create": False, "fresh": False,
        "database": project.database, "oid": oid, "system": system,
        "app": project.users["app"], "jobs": project.users["jobs"],
        "source_writes": receipt["source_writes"],
    }))
    # Re-read the rendered profile after the SQL checks, immediately before Compose starts the host.
    project.check_migrator()
    print(f"Квитанция и закрытый доступ к {project.database} проверены. Запуск миграций EF.", flush=True)
    project.run_migrator(system, oid)
    print("Миграции завершены. Для сверки данных и выдачи прав отдельно выполните --apply --from-transfer.")


def install(project, mode, fresh, receipt):
    writing = mode in ("apply", "refresh")
    transfer = mode == "apply" and not fresh
    if transfer and not (receipt and receipt.get("original")):
        raise MigrationError("Перед выдачей прав необходима сверенная опись переносимых строк.")
    names = project.users
    # The result contains only public identifiers. Validate them again under the DDL lock.
    info = json.loads(project.query("owner", [
        "SET TRANSACTION READ ONLY",
        "SELECT json_build_object('system', (pg_catalog.pg_control_system()).system_identifier::text, "
        "'oid', oid::text, 'roles', (SELECT count(*) FROM pg_catalog.pg_roles "
        f"WHERE rolname IN ('{names['app']}','{names['jobs']}'))) FROM pg_catalog.pg_database "
        "WHERE datname=current_database()",
    ]))
    if receipt and (receipt["target"] != project.database or receipt["system"] != info["system"]
                    or receipt["database_oid"] != info["oid"]):
        raise MigrationError("Квитанция относится к другому кластеру, имени или OID базы.")
    create = info["roles"] == 0 and mode == "apply"
    if not create:
        if info["roles"] != 2:
            raise MigrationError("Ожидается пара ролей этой установки. Не создаём и не заменяем чужие роли.")
        project.check_logins(info["oid"])

    commands = preflight({
        "mode": mode, "write": writing, "create": create, "fresh": fresh,
        "database": project.database, "oid": info["oid"], "system": info["system"],
        "app": names["app"], "jobs": names["jobs"], "modules": models(),
        "source_writes": receipt["source_writes"] if receipt else {},
        "original": receipt["original"] if transfer else {},
    })
    if transfer:
        print("Сверка исходных строк и последовательностей в новой базе после EF до выдачи прав.", flush=True)
        # A long scan must not hide a new connection or a write to the legacy databases.
        commands.extend([
            f"SET LOCAL statement_timeout='{RECONCILE_SECONDS}s'", POST_DDL,
            "SET LOCAL statement_timeout='60s'; SELECT pg_stat_clear_snapshot()", PREFLIGHT,
        ])
    if create:
        commands.append("SET LOCAL password_encryption='scram-sha-256'")
        for tag, rls in (("app", "NOBYPASSRLS"), ("jobs", "BYPASSRLS")):
            commands += [
                f'CREATE ROLE "{names[tag]}" LOGIN NOINHERIT NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION {rls}',
                "\\password " + names[tag],
            ]
    commands.extend([(HERE / "roles.sql").read_text(), (HERE / "objects.sql").read_text()])
    if project.postgres() != project.container:
        raise MigrationError("Контейнер PostgreSQL сменился во время проверки.")
    project.query("owner", commands, create=create, extra_seconds=RECONCILE_SECONDS if transfer else 0)
    if writing:
        project.check_logins(info["oid"])
    print(f"Проверены {project.database}, семь схем EF, Hangfire и подключения обеих ролей. Режим {mode}.")


def main():
    parser = argparse.ArgumentParser(description="Первый запуск миграций после переноса и права приложения Sellevate.",
                                     allow_abbrev=False)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--check-config", dest="mode", action="store_const", const="config",
                      help="проверить имена и параметры Compose до запуска миграций, без подключения к БД")
    mode.add_argument("--verify", dest="mode", action="store_const", const="verify",
                      help="проверить права и подключения без изменений (по умолчанию)")
    mode.add_argument("--check-existing", dest="mode", action="store_const", const="check",
                      help="проверить существующую установку перед обновлением EF")
    mode.add_argument("--migrate", dest="mode", action="store_const", const="migrate",
                      help="после --verify переноса выполнить только миграции EF без выдачи доступа")
    mode.add_argument("--apply", dest="mode", action="store_const", const="apply",
                      help="первая выдача доступа после переноса или установки")
    mode.add_argument("--refresh", dest="mode", action="store_const", const="refresh",
                      help="выдать права существующим ролям после обновления EF")
    source = parser.add_mutually_exclusive_group()
    source.add_argument("--from-transfer", type=Path, metavar="КАТАЛОГ", help="проверенный запуск переноса семи баз")
    source.add_argument("--fresh", action="store_true", help="первая выдача на новой установке с завершённым seed")
    parser.add_argument("--project-dir", type=Path, default=ROOT, help="каталог установки с Compose и .env")
    parser.set_defaults(mode="verify")
    args = parser.parse_args()
    if args.mode == "migrate":
        if not args.from_transfer:
            parser.error("--migrate требует --from-transfer КАТАЛОГ проверенного переноса.")
    elif (args.mode == "apply") != bool(args.from_transfer or args.fresh):
        parser.error("Для --apply нужен --from-transfer КАТАЛОГ или --fresh. Для --migrate нужен --from-transfer.")
    if sys.version_info < (3, 9):
        parser.error("Нужен Python 3.9 или новее.")
    try:
        path = args.project_dir.expanduser().resolve(strict=True)
        with ExitStack() as stack:
            stack.enter_context(project_lock(path))
            if args.mode == "config":
                _, database, _, _ = settings(path)
                print(f"Проверена конфигурация Compose для {database} и трёх раздельных ролей.")
                return 0
            receipt = None
            if args.from_transfer:
                folder = args.from_transfer.expanduser()
                stack.enter_context(locked_run(folder))
                receipt = transfer_receipt(folder)
            project = Project(path, args.mode in ("apply", "refresh", "migrate"))
            if args.mode == "migrate":
                migrate(project, receipt)
            else:
                install(project, args.mode, args.fresh, receipt)
    except MigrationError as error:
        print(f"Остановлено. {error} Не открывайте трафик.", file=sys.stderr)
        return 1
    except BlockingIOError:
        print("Идёт другая операция с этим каталогом установки.", file=sys.stderr)
        return 1
    except (OSError, ValueError, KeyError, TypeError, subprocess.TimeoutExpired, KeyboardInterrupt) as error:
        print(f"Проверьте конфигурацию Compose, доступ к Docker и файлы запуска ({type(error).__name__}). "
              "Не открывайте трафик.", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
