"""Read-only tenant policy and index checks for the currently installed monolith."""
import argparse
import json
from pathlib import Path
import re
import subprocess
import sys

from scripts.monolith_migration.__main__ import project_lock
from scripts.monolith_migration.commands import MigrationError, ROOT
from scripts.monolith_migration.postgres import TARGET
from .monolith.__main__ import install, models
from .monolith.project import Project


SQL = Path(__file__).parent / "sql"


def contract():
    """Use only model identifiers from generated contracts. Never execute contract DDL."""
    tables, indexes = [], []
    for schema, model in models().items():
        ddl = (ROOT / "docs/contracts/database" / f"{schema}.sql").read_text(encoding="utf-8")
        protected = re.findall(r'^CREATE POLICY "(\w+)_tenant_isolation" ON ', ddl, re.MULTILINE)
        if not protected or len(set(protected)) != ddl.count("CREATE POLICY "):
            raise MigrationError(f"Проверьте политики в контракте {schema}.")
        for table in protected:
            columns = re.search(rf'CREATE TABLE {schema}\."{table}" \((.*?)\n\);', ddl, re.DOTALL)
            if table not in model["tables"] or not columns or '"OrganizationId" uuid' not in columns[1]:
                raise MigrationError(f"Контракт {schema}.{table} расходится с моделью.")
            tables.append({"ns": schema, "tbl": table, "shared": '"OrganizationId" uuid NOT NULL' not in columns[1]})
        found = re.findall(rf'^CREATE (UNIQUE )?INDEX "([\w~]+)" ON {schema}\."(\w+)" ', ddl, re.MULTILINE)
        if not found or len(found) != len(re.findall(r'^CREATE (?:UNIQUE )?INDEX ', ddl, re.MULTILINE)):
            raise MigrationError(f"Проверьте индексы в контракте {schema}.")
        for unique, index, table in found:
            if table not in model["tables"]:
                raise MigrationError(f"Индекс {schema}.{index} вне модели.")
            indexes.append({"ns": schema, "tbl": table, "idx": index, "is_unique": bool(unique)})
    if len(tables) != 52:
        raise MigrationError("Ожидаются 52 таблицы с изоляцией. Проверьте релиз и контракты.")
    return {"tables": tables, "indexes": indexes}


def verify(project, check_data):
    if not TARGET.fullmatch(project.database):
        raise MigrationError("Проверка разрешена только в новой базе монолита.")
    expected = contract()
    install(project, "verify", False, None)
    if project.postgres() != project.container:
        raise MigrationError("Сменился контейнер PostgreSQL.")
    expected["database"] = project.database
    value = json.dumps(expected, separators=(",", ":")).replace("'", "''")
    commands = [
        "SET TRANSACTION ISOLATION LEVEL REPEATABLE READ, READ ONLY",
        "SET LOCAL search_path = pg_catalog, pg_temp; SET LOCAL standard_conforming_strings=on; "
        "SET LOCAL lock_timeout='5s'; SET LOCAL statement_timeout='60s'; SET LOCAL row_security=on",
        f"SET LOCAL sellevate.tenancy = '{value}'",
        (SQL / "verify.sql").read_text(encoding="utf-8"),
    ]
    if check_data:
        commands.append((SQL / "verify_links.sql").read_text(encoding="utf-8"))
    problems = project.query("app", commands)
    if problems:
        raise MigrationError(f"Нарушена изоляция или структура базы.\n{problems}")
    print(f"Проверены политики RLS для {len(expected['tables'])} таблиц и {len(expected['indexes'])} индексов.")
    if check_data:
        print("Проверены связи между таблицами с RLS.")


def main():
    parser = argparse.ArgumentParser(description="Сверить права, историю EF, политики и индексы без записи в базу.")
    parser.add_argument("--project-dir", type=Path, default=ROOT, help="каталог установки с Compose и .env")
    parser.add_argument("--check-data", action="store_true", help="проверить принадлежность связанных данных организациям")
    args = parser.parse_args()
    try:
        path = args.project_dir.expanduser().resolve(strict=True)
        with project_lock(path):
            verify(Project(path, writing=False), args.check_data)
    except MigrationError as error:
        print(f"Остановлено. {error}", file=sys.stderr)
        return 1
    except BlockingIOError:
        print("Идёт другая операция с этим каталогом установки.", file=sys.stderr)
        return 1
    except (OSError, ValueError, KeyError, TypeError, subprocess.TimeoutExpired, KeyboardInterrupt) as error:
        print(f"Проверьте Compose, доступ к Docker и контракты ({type(error).__name__}).", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
