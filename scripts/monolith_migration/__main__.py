"""Запуск со старой установки Sellevate, пока доступны PostgreSQL и прежний брокер."""
import argparse
from contextlib import contextmanager
import fcntl
import os
from pathlib import Path
import shlex
import sys

from .commands import Compose, MigrationError, ROOT
from .migration import Migration, verify_transfer


@contextmanager
def project_lock(project):
    # Две отдельно извлечённые копии инструмента тоже должны исключать друг друга.
    fd = os.open(project, os.O_RDONLY | os.O_DIRECTORY)
    try:
        fcntl.flock(fd, fcntl.LOCK_EX | fcntl.LOCK_NB)
        yield
    finally:
        os.close(fd)


def main():
    parser = argparse.ArgumentParser(description="Семь баз Sellevate → одна новая база PostgreSQL 17.",
                                     allow_abbrev=False)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--plan", action="store_true", help="проверить готовность без записи (по умолчанию)")
    mode.add_argument("--apply", action="store_true", help="сделать копии, восстановить, проверить и назвать новую базу")
    mode.add_argument("--verify", type=Path, metavar="КАТАЛОГ", help="перепроверить результат до открытия записи")
    parser.add_argument("--target", help="имя новой базы (по умолчанию sellevate_monolith)")
    parser.add_argument("--project-dir", type=Path, default=ROOT,
                        help="каталог действующей установки с Compose и .env")
    parser.add_argument("--backup-dir", type=Path,
                        help="родительский каталог для новой копии, вне репозитория")
    args = parser.parse_args()
    if args.verify and (args.target is not None or args.backup_dir is not None):
        parser.error("--verify использует цель и каталог из указанного запуска.")
    if sys.version_info < (3, 9):
        parser.error("Нужен Python 3.9 или новее.")
    target = args.target if args.target is not None else "sellevate_monolith"
    root = args.backup_dir or (Path.home() / "sellevate-backups")
    os.umask(0o077)
    try:
        project = args.project_dir.expanduser().resolve(strict=True)
        with project_lock(project):
            print(f"Исходный проект Compose — {project}", flush=True)
            if args.verify:
                verify_transfer(args.verify.expanduser(), lambda: Migration(Compose(project)))
                return 0
            migration = Migration(Compose(project))
            if args.apply:
                folder = migration.prepare(target, root.expanduser().resolve())
                print("До переключения выполните повторную сверку")
                print(shlex.join([str(ROOT / "scripts/migrate-services-to-monolith.sh"),
                                  "--project-dir", str(project), "--verify", str(folder)]))
            else:
                print(f"Проверка без изменений. Целевая база — {target}.", flush=True)
                migration.preflight(target, root.expanduser().resolve(), plan=True)
                print("Предварительные проверки пройдены. Изменений нет.")
    except BlockingIOError:
        print("Уже идёт проверка или перенос в этом каталоге установки.", file=sys.stderr)
        return 1
    except (MigrationError, OSError, ValueError, KeyError, TypeError, KeyboardInterrupt) as error:
        print(f"Остановлено. {error}\nНе переключайте приложение. Исходные базы скрипт не изменяет.",
              file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
