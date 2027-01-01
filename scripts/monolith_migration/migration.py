"""Подготовка проверенной копии. Перевод трафика и запуск приложений сюда не входят."""
from contextlib import contextmanager
from datetime import datetime, timezone
import fcntl
import hashlib
import json
import os
from pathlib import Path
import shutil
import stat
import tempfile

from .broker import check_broker
from .commands import MigrationError, ROOT
from .postgres import MODULES, OUTBOX, OUTBOX_MODULES, TARGET, Postgres


RECEIPT_KIND = "sellevate.monolith.verified.v1"
RECEIPT_FIELDS = {"kind", "target", "system", "database_oid", "manifest_sha256",
                  "source_writes", "verified_at_utc"}


def digest(path):
    checksum = hashlib.sha256()
    with path.open("rb") as file:
        for block in iter(lambda: file.read(1024 * 1024), b""):
            checksum.update(block)
    return checksum.hexdigest()


def save(path, data):
    with path.open("x", encoding="utf-8") as file:
        json.dump(data, file, ensure_ascii=False, indent=2, sort_keys=True)
        file.write("\n")
        file.flush()
        os.fsync(file.fileno())
    directory = os.open(path.parent, os.O_RDONLY | os.O_DIRECTORY)
    try:
        os.fsync(directory)
    finally:
        os.close(directory)


def check_archives(folder, hashes):
    if set(hashes) != set(MODULES):
        raise MigrationError("В описи нет полного набора семи архивов.")
    for db, expected in hashes.items():
        path = folder / f"{db}.dump"
        if not path.is_file() or path.is_symlink() or digest(path) != expected:
            raise MigrationError(f"Контрольная сумма архива {db} не совпадает или архив отсутствует.")


@contextmanager
def locked_run(folder):
    """The verifier and the role installer must agree on one private, immutable set of backups."""
    fd = os.open(folder, os.O_RDONLY | os.O_DIRECTORY | os.O_NOFOLLOW)
    try:
        info = os.fstat(fd)
        if info.st_uid != os.geteuid() or info.st_mode & 0o077:
            raise MigrationError("Ожидается закрытый каталог запуска своего пользователя (0700).")
        try:
            fcntl.flock(fd, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except BlockingIOError as exc:
            raise MigrationError("Уже идёт проверка этого запуска или выдача прав.") from exc
        yield fd
    finally:
        os.close(fd)


def read_record(path):
    fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK)
    with os.fdopen(fd, encoding="utf-8") as stream:
        info = os.fstat(fd)
        if (not stat.S_ISREG(info.st_mode) or info.st_nlink != 1
                or info.st_uid != os.geteuid() or info.st_mode & 0o022):
            raise MigrationError("Ожидается собственный защищённый файл запуска без ссылок.")
        record = json.load(stream)
        if not isinstance(record, dict):
            raise MigrationError("Неверный формат файла запуска.")
        return record


def completed_run(folder):
    complete = read_record(folder / "complete.json")
    report = read_record(folder / "manifest.json")
    run = read_record(folder / "run.json")
    if digest(folder / "manifest.json") != complete["manifest_sha256"]:
        raise MigrationError("Контрольная сумма описи изменилась.")
    if (report["version"] != 1 or not TARGET.fullmatch(report["target"])
            or run["target"] != report["target"] or run["system"] != report["system"]
            or set(report["source"]) - {"hangfire"} != set(MODULES)):
        raise MigrationError("Версия или содержимое описи не соответствует запуску.")
    return report, {
        "kind": RECEIPT_KIND, "target": report["target"], "system": report["system"],
        "database_oid": complete["database_oid"], "manifest_sha256": complete["manifest_sha256"],
    }


def verified_run(folder):
    """Call under locked_run before granting the very first CONNECT."""
    report, expected = completed_run(folder)
    receipt = read_record(folder / "verified.json")
    if (set(receipt) != RECEIPT_FIELDS or any(receipt.get(key) != value for key, value in expected.items())
            or not isinstance(receipt["source_writes"], dict)
            or set(receipt["source_writes"]) != set(MODULES)):
        raise MigrationError("Квитанция сверки не соответствует запуску.")
    check_archives(folder, report["sha256"])
    return receipt


def verify_transfer(folder, load_migration):
    # Invalidate a previous success before looking up the containers. Even an interrupted
    # retry or an unavailable broker must leave no usable receipt for a stale snapshot.
    with locked_run(folder) as directory:
        path = folder / "verified.json"
        if path.is_symlink() or path.exists():
            previous = read_record(path)
            run = read_record(folder / "run.json")
            if (previous.get("kind") != RECEIPT_KIND or set(previous) != RECEIPT_FIELDS
                    or previous["target"] != run["target"] or previous["system"] != run["system"]):
                raise MigrationError("Посторонний файл verified.json. Не изменён.")
            path.unlink()
            os.fsync(directory)

        report, receipt = completed_run(folder)
        source_writes = load_migration().verify_snapshot(folder, report, receipt)
        if completed_run(folder) != (report, receipt):
            raise MigrationError("Во время сверки изменилась опись.")
        receipt["source_writes"] = source_writes
        receipt["verified_at_utc"] = datetime.now(timezone.utc).isoformat()
        # A fully flushed file is linked without replacing an existing filesystem entry.
        with tempfile.TemporaryDirectory(dir=folder) as temp:
            staged = Path(temp) / "verified.json"
            save(staged, receipt)
            os.link(staged, path)
        os.fsync(directory)
        print("Сверка пройдена. Источники, архивы и новая база совпадают с описью. Сохранена verified.json.")


def expected_target(source):
    # Архив хранит все строки каждой исходной базы, включая доставленные события.
    # Единственное исключение из переноса — три уже разгруженные таблицы outbox.
    result = {name: dict(items) for name, items in source.items()}
    for db in OUTBOX_MODULES:
        for kind in ("table", "rows"):
            del result[db][f"{kind}:{OUTBOX}"]
    return result


def compare(expected, actual, label):
    if set(expected) != set(actual):
        raise MigrationError(f"{label} — набор схем изменился.")
    for schema, objects in expected.items():
        other = actual[schema]
        for name in sorted(objects.keys() | other.keys()):
            if objects.get(name) != other.get(name):
                raise MigrationError(f"{label} — расхождение {schema} / {name}.")


def available_space(parent):
    while not parent.exists():
        parent = parent.parent
    return shutil.disk_usage(parent).free


class Migration:
    def __init__(self, compose):
        self.compose = compose
        self.pg = Postgres(compose)

    def preflight(self, target, root, *, plan=False):
        status = self.pg.cluster(target)
        print(f"Кластер PostgreSQL — {status['system']}. Цель — {target}.", flush=True)
        blockers = []
        if status["exists"]:
            blockers.append(f"База {target} уже существует. Перезапись исключена.")
        active = self.compose.running_writers()
        if active:
            blockers.append("Сначала остановите запись — " + ", ".join(active))
        if status["sessions"] or status["prepared"]:
            blockers.append("Есть клиентские подключения или подготовленные транзакции в исходных базах.")
        for db in MODULES:
            info = self.pg.inspect_source(db)
            print(f"{db}: таблиц {info['tables']}, миграций {info['migrations']}, ожидают отправки {info['pending']}")
            if info["pending"]:
                blockers.append(f"{db} — остались неотправленные сообщения.")
        # На одной машине архивы, новая база и временные файлы могут делить диск.
        reserve = status["size"] * 4 + 512 * 1024**2
        print(f"Исходные базы {status['size'] // 1024**2} МиБ. Резерв свободного места {reserve // 1024**2} МиБ.")
        if min(available_space(root), self.compose.data_space()) < reserve:
            blockers.append("Недостаточно места для копий, индексов и временных файлов.")
        if any(root == path or path in root.parents for path in (ROOT, self.compose.project_dir)):
            blockers.append("Каталог резервных копий должен быть вне репозитория и каталога установки.")
        if blockers and not plan:
            raise MigrationError("\n".join(blockers))
        try:
            offsets = check_broker(self.compose)
        except MigrationError as error:
            blockers.append(str(error))
        if blockers:
            raise MigrationError("\n".join(blockers))
        return status, offsets

    def check_offline(self, report, writes):
        status = self.pg.cluster(report["target"])
        if status["system"] != report["system"] or status["sessions"] or status["prepared"]:
            raise MigrationError("Сменился кластер или возобновились подключения к исходным базам.")
        if status["writes"] != writes:
            raise MigrationError("В исходных базах менялись данные или статистика. Повторите проверку с остановленной записью.")
        if self.compose.running_writers():
            raise MigrationError("Прежние сервисы возобновили работу.")

    def stable_sources(self, report, writes):
        self.check_offline(report, writes)
        for db in MODULES:
            if self.pg.inspect_source(db)["pending"]:
                raise MigrationError(f"{db} — возникли новые сообщения outbox.")
        compare(report["source"], self.pg.snapshot(), "Содержимое источника изменилось")
        if check_broker(self.compose) != report["kafka"]:
            raise MigrationError("В Kafka изменились смещения.")
        self.check_offline(report, writes)

    def prepare(self, target, root):
        status, offsets = self.preflight(target, root)
        system = status["system"]
        root.mkdir(mode=0o700, parents=True, exist_ok=True)
        stamp = datetime.now(timezone.utc).strftime("%Y%m%dT%H%M%SZ")
        folder = Path(tempfile.mkdtemp(prefix=f"{stamp}-", dir=root))
        print(f"Закрытый каталог резервных копий — {folder}", flush=True)
        save(folder / "run.json", {"stage": self.pg.stage, "target": target, "system": system})
        source = self.pg.snapshot()
        hashes = {}
        for db in MODULES:
            print(f"Полная резервная копия {db}", flush=True)
            archive = folder / f"{db}.dump"
            self.pg.dump(db, archive)
            hashes[db] = digest(archive)
        report = {"version": 1, "system": system, "target": target, "source": source, "sha256": hashes, "kafka": offsets}
        save(folder / "manifest.json", report)
        manifest_hash = digest(folder / "manifest.json")
        check_archives(folder, hashes)
        self.check_offline(report, status["writes"])
        print(f"Восстановление в новую изолированную базу {self.pg.stage}", flush=True)
        self.pg.create_stage()
        with tempfile.TemporaryDirectory(dir=folder) as temp:
            for db in MODULES:
                print(f"Перенос схемы {db}", flush=True)
                archive = folder / f"{db}.dump"
                if db in OUTBOX_MODULES:
                    archive = Path(temp) / f"{db}.dump"
                    self.pg.dump(db, archive, omit_outbox=True)
                self.pg.import_schema(db, archive)
        print("Обновление статистики временной базы перед сверкой", flush=True)
        self.pg.analyze_stage()
        print("Сверка таблиц, данных, последовательностей, политик и очередей", flush=True)
        state = self.pg.destination_state(self.pg.stage)
        compare(expected_target(source), self.pg.snapshot(self.pg.stage), "Новая база")
        check_archives(folder, hashes)
        self.stable_sources(report, status["writes"])
        if state != self.pg.destination_state(self.pg.stage) or digest(folder / "manifest.json") != manifest_hash:
            raise MigrationError("Во время сверки изменилась новая база или опись.")
        self.pg.publish(target)
        if state != self.pg.destination_state(target):
            raise MigrationError("Новая база изменилась в ходе переименования.")
        save(folder / "complete.json", {"manifest_sha256": manifest_hash, "database_oid": state["oid"]})
        print(f"Подготовлена база {target}. Доступ PUBLIC закрыт. Приложения не переключались.")
        print(f"Контрольная сумма описи — {manifest_hash}")
        return folder

    def verify(self, folder):
        verify_transfer(folder, lambda: self)

    def verify_snapshot(self, folder, report, receipt):
        status = self.pg.cluster(report["target"])
        if not status["exists"]:
            raise MigrationError("Версия описи не поддерживается или нет подготовленной базы.")
        self.check_offline(report, status["writes"])
        state = self.pg.destination_state(report["target"])
        if state["oid"] != receipt["database_oid"]:
            raise MigrationError("Под именем цели обнаружена другая база.")
        check_archives(folder, report["sha256"])
        compare(expected_target(report["source"]), self.pg.snapshot(report["target"]), "Новая база")
        self.stable_sources(report, status["writes"])
        if self.pg.destination_state(report["target"]) != state:
            raise MigrationError("Новая база изменилась во время повторной сверки.")
        return status["writes"]
