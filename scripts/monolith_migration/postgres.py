"""Перенос схем штатными средствами PostgreSQL, без преобразования текстового дампа."""
import hashlib
import json
import os
from pathlib import Path
import re
import secrets

from .commands import MigrationError


# Срез исходных моделей и историй EF. После удаления прежних проектов перенос
# должен по-прежнему проверять именно их, независимо от новых моделей монолита.
MODULES = json.loads(Path(__file__).with_name("source.json").read_text())
LEARNING_TRIGGERS = json.loads(Path(__file__).with_name("learning_triggers.json").read_text())
OUTBOX_MODULES = {"identity", "gamification", "learning"}
HISTORY = "__EFMigrationsHistory"
OUTBOX = "OutboxMessages"
TARGET = re.compile(r"sellevate_monolith(?:_[a-z0-9_]{1,30})?")
SOURCES = ", ".join(f"'{db}'" for db in MODULES)


def with_row_digest(path):
    """Keep the original v1 digest identical before transfer and after EF migration."""
    statement = path.read_text()
    if statement.count("{{ROW_DIGEST}}") != 1:
        raise MigrationError("В SQL отсутствует однозначная точка расчёта контрольной суммы строк.")
    return statement.replace("{{ROW_DIGEST}}", Path(__file__).with_name("row_digest.sql").read_text())


FINGERPRINT = with_row_digest(Path(__file__).with_name("fingerprint.sql"))


class Postgres:
    def __init__(self, compose):
        self.command = compose.postgres_command
        self.stage = "sellevate_build_" + secrets.token_hex(10)

    def read(self, db, sql, schema="public"):
        result = self.command(
            "psql", ["-XAtq", "-w", "-v", "ON_ERROR_STOP=1", "-v", f"schema={schema}", "-d", db],
            description=f"Проверка базы {db}, схема {schema}", sql=sql,
        )
        return [json.loads(row) for row in result.splitlines() if row.strip()]

    def _write(self, db, sql):
        if db not in ("postgres", self.stage):
            raise MigrationError("Запись в исходную базу запрещена.")
        self.command(
            "psql", ["-Xq", "-w", "-v", "ON_ERROR_STOP=1", "-d", db],
            description=f"Подготовка новой базы через {db}", sql=sql, writable=True,
        )

    def cluster(self, target):
        if not TARGET.fullmatch(target):
            raise MigrationError("Имя цели должно иметь вид sellevate_monolith или sellevate_monolith_имя.")
        status, databases, clients = self.read("postgres", f"""
            SELECT json_build_object('system', (pg_control_system()).system_identifier::text,
                'version', current_setting('server_version_num')::int / 10000,
                'admin', (SELECT rolsuper FROM pg_roles WHERE rolname=current_user),
                'recovery', pg_is_in_recovery(),
                'tracking', current_setting('track_counts')::boolean,
                'exists', EXISTS(SELECT FROM pg_database WHERE datname='{target}'));
            SELECT json_object_agg(d.datname, json_build_object('size', pg_database_size(d.datname),
                'locale', json_build_array(encoding, datlocprovider, datcollate, datctype, datlocale),
                'writes', json_build_array(s.tup_inserted, s.tup_updated, s.tup_deleted, s.stats_reset)))
            FROM pg_database d JOIN pg_stat_database s ON s.datid=d.oid
            WHERE d.datname IN ({SOURCES}, 'template0');
            SELECT json_build_object(
                'sessions', (SELECT count(*) FROM pg_stat_activity WHERE datname IN ({SOURCES})
                             AND backend_type='client backend'),
                'prepared', (SELECT count(*) FROM pg_prepared_xacts WHERE database IN ({SOURCES})));
        """)
        if status["version"] != 17 or not status["admin"] or status["recovery"]:
            raise MigrationError("Нужен основной PostgreSQL 17 и администратор для полной копии с RLS.")
        if not status["tracking"]:
            raise MigrationError("Для контроля записи нужен включённый track_counts.")
        missing = set(MODULES) - databases.keys()
        if missing:
            raise MigrationError("Отсутствуют исходные базы — " + ", ".join(sorted(missing)))
        if any(db["locale"] != databases["template0"]["locale"] for db in databases.values()):
            raise MigrationError("Кодировка или локаль исходных баз отличаются от template0.")
        status["size"] = sum(databases[name]["size"] for name in MODULES)
        status["writes"] = {name: databases[name]["writes"] for name in MODULES}
        return {**status, **clients}

    def destination_state(self, db):
        if db != self.stage and not TARGET.fullmatch(db):
            raise MigrationError("Недопустимое имя базы для сверки.")
        rows = self.read("postgres", f"""
            SELECT json_build_object('oid', d.oid::text, 'writes',
                json_build_array(s.tup_inserted, s.tup_updated, s.tup_deleted, s.stats_reset))
            FROM pg_database d JOIN pg_stat_database s ON s.datid=d.oid
            WHERE d.datname='{db}' AND pg_get_userbyid(d.datdba)=current_user AND d.datallowconn
              AND NOT EXISTS (SELECT FROM aclexplode(coalesce(d.datacl, acldefault('d', d.datdba))) a
                              WHERE a.grantee<>d.datdba AND a.privilege_type='CONNECT')
              AND NOT EXISTS (SELECT FROM pg_stat_activity WHERE datid=d.oid AND backend_type='client backend')
              AND NOT EXISTS (SELECT FROM pg_prepared_xacts WHERE database=d.datname);
        """)
        if len(rows) != 1:
            raise MigrationError(f"База {db} отсутствует, занята или права подключения изменились.")
        return rows[0]

    def inspect_source(self, db):
        schemas, tables, unsupported, routines = self.read(db, """
            SET search_path = pg_catalog, public;
            SELECT json_agg(nspname) FROM pg_namespace
            WHERE left(nspname, 3) <> 'pg_' AND nspname <> 'information_schema';
            SELECT coalesce(json_agg(relname), '[]') FROM pg_class
            WHERE relnamespace='public'::regnamespace AND relkind='r';
            SELECT json_build_object(
                'extensions', EXISTS(SELECT FROM pg_extension WHERE extname <> 'plpgsql'),
                'large_objects', EXISTS(SELECT FROM pg_largeobject_metadata),
                'replication', EXISTS(SELECT FROM pg_publication) OR
                    EXISTS(SELECT FROM pg_subscription WHERE subdbid=(SELECT oid FROM pg_database
                        WHERE datname=current_database())),
                'event_triggers', EXISTS(SELECT FROM pg_event_trigger),
                'global_grants', EXISTS(SELECT FROM pg_default_acl WHERE defaclnamespace=0),
                'database_settings', EXISTS(SELECT FROM pg_db_role_setting WHERE setdatabase=(
                    SELECT oid FROM pg_database WHERE datname=current_database())),
                'relations', EXISTS(SELECT FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace
                    WHERE n.nspname IN ('public', 'hangfire') AND c.relkind IN ('p','v','m','f')),
                'inheritance', EXISTS(SELECT FROM pg_inherits i JOIN pg_class c ON c.oid=i.inhrelid
                    JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname IN ('public','hangfire')),
                'references', EXISTS(SELECT FROM pg_proc p JOIN pg_namespace n ON n.oid=p.pronamespace
                    WHERE n.nspname IN ('public','hangfire') AND (p.prosrc ~* '("?public"?)[[:space:]]*\\.'
                         OR (n.nspname='public' AND p.proconfig::text ILIKE '%search_path%'))));
            SELECT json_build_object(
               'functions', coalesce((SELECT json_agg(json_build_array(p.proname, l.lanname, p.pronargs, p.prorettype::regtype, p.prosecdef,
                   encode(sha256(convert_to(replace(p.prosrc, chr(13), ''), 'UTF8')), 'hex')) ORDER BY p.proname COLLATE "C")
                   FROM pg_proc p JOIN pg_language l ON l.oid=p.prolang WHERE p.pronamespace='public'::regnamespace), '[]'),
               'triggers', coalesce((SELECT json_agg(json_build_array(t.tgenabled, pg_get_triggerdef(t.oid)) ORDER BY t.tgname COLLATE "C")
                   FROM pg_trigger t JOIN pg_class c ON c.oid=t.tgrelid
                   WHERE c.relnamespace='public'::regnamespace AND NOT t.tgisinternal), '[]'));
        """)
        # A custom trigger can resolve unqualified names in a different schema after the move.
        # Match the five learning definitions from PostgreSQL 17 on the legacy migration fixture.
        expected = LEARNING_TRIGGERS if db == "learning" else {"functions": [], "triggers": []}
        if routines != expected:
            raise MigrationError(f"{db} — неизвестные или изменённые функции и триггеры в public.")
        allowed = {"public", "hangfire"} if db == "gamification" else {"public"}
        if set(schemas) - allowed or any(unsupported.values()):
            reasons = sorted(set(schemas) - allowed) + [key for key, value in unsupported.items() if value]
            raise MigrationError(f"{db} содержит объекты для отдельной проверки — {', '.join(reasons)}.")
        required = set(MODULES[db]["tables"]) | {HISTORY}
        missing = required - set(tables)
        if missing:
            raise MigrationError(f"{db} — нет обязательных таблиц {', '.join(sorted(missing))}.")
        if db not in OUTBOX_MODULES and OUTBOX in tables:
            raise MigrationError(f"{db} — неизвестная очередь outbox.")
        pending = f'SELECT count(*) FROM public."{OUTBOX}" WHERE "DispatchedAt" IS NULL' if db in OUTBOX_MODULES else "SELECT 0"
        history, waiting = self.read(db, f'SELECT json_agg("MigrationId") FROM public."{HISTORY}"; {pending};')
        if sorted(history or []) != MODULES[db]["migrations"]:
            raise MigrationError(f"{db} — история EF не совпадает с версией переноса. Сверьте ревизию установки.")
        return {"tables": len(tables), "migrations": len(history), "pending": waiting}

    def fingerprint(self, db, schema):
        items = self.read(db, FINGERPRINT, schema)
        result = {}
        for kind, name, *values in items:
            if schema == "learning" and kind == "function" and name == "program_item_reject_frozen_change()":
                # Единственная намеренная настройка в целевой схеме, см. import_schema.
                if values[-1] != ["search_path=pg_catalog, learning, pg_temp"]:
                    raise MigrationError("Не закреплена схема для проверки состава программы.")
                values[-1] = None
            result[f"{kind}:{name}"] = (
                values if kind == "rows" else hashlib.sha256(json.dumps(values).encode()).hexdigest()
            )
        if len(result) != len(items) or "namespace:grants" not in result:
            raise MigrationError(f"Не удалось однозначно сверить схему {db}.{schema}.")
        return result

    def snapshot(self, destination=None):
        results = {}
        for module in MODULES:
            results[module] = self.fingerprint(destination or module, module if destination else "public")
        if self.has_hangfire(destination or "gamification"):
            results["hangfire"] = self.fingerprint(destination or "gamification", "hangfire")
        if destination:
            unexpected = self.read(destination, f"""
                SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace
                WHERE (left(n.nspname, 3) <> 'pg_' AND n.nspname NOT IN ({SOURCES},'hangfire','information_schema')
                    AND c.relkind IN ('r','p','v','m','S','f'))
                    OR c.relname='OutboxMessages';
            """)[0]
            if unexpected:
                raise MigrationError("В новой базе обнаружены лишние таблицы или outbox.")
        return results

    def has_hangfire(self, db):
        return self.read(db, "SELECT to_json(to_regnamespace('hangfire') IS NOT NULL);")[0]

    def dump(self, db, path, *, omit_outbox=False):
        if db not in MODULES or (omit_outbox and db not in OUTBOX_MODULES):
            raise MigrationError("Неизвестный источник или недопустимое исключение таблицы.")
        args = ["-Fc", "-w", "--lock-wait-timeout=15s", "-d", db]
        if omit_outbox:
            args.append('--exclude-table=public."OutboxMessages"')
        with path.open("xb") as file:
            self.command("pg_dump", args, description=f"Копирование {db}", output=file)
            os.fsync(file.fileno())
        # Прочитать и распаковать архив целиком. Одного списка объектов недостаточно.
        with path.open("rb") as file:
            self.command("pg_restore", ["--exit-on-error", "--file=/dev/null"],
                         description=f"Проверка архива {db}", source=file)

    def create_stage(self):
        self._write("postgres", f"""
            CREATE DATABASE {self.stage} TEMPLATE template0 CONNECTION LIMIT 0;
            REVOKE ALL ON DATABASE {self.stage} FROM PUBLIC;
        """)

    def analyze_stage(self):
        # Импорт меняет и служебные каталоги. Автоанализ во время сверки меняет
        # pg_stat_database даже без клиентской записи. Обслуживаем только новую
        # временную базу до снятия счётчиков, не исключая ни одну запись из проверки.
        self._write(self.stage, "VACUUM (ANALYZE);")

    def import_schema(self, db, archive):
        if db not in MODULES:
            raise MigrationError("Неизвестный модуль.")
        with archive.open("rb") as file:
            self.command(
                "pg_restore", ["--single-transaction", "--exit-on-error", "-w", "-d", self.stage],
                source=file, writable=True, description=f"Восстановление {db} в отдельную базу",
            )
        # PostgreSQL переносит связанные объекты по OID. Не выполняем замену 'public'
        # в SQL или в данных клиента. Следующий архив получает новую пустую схему.
        self._write(self.stage, f"""
            BEGIN;
            ALTER SCHEMA public RENAME TO "{db}";
            CREATE SCHEMA public AUTHORIZATION pg_database_owner;
            GRANT USAGE ON SCHEMA public TO PUBLIC;
            COMMIT;
        """)
        # Эта триггерная функция обращается к "ProgramVersions" без имени схемы.
        # Она должна работать и при общей транзакции с другим модулем.
        if db == "learning":
            self._write(self.stage, """
                ALTER FUNCTION learning.program_item_reject_frozen_change()
                    SET search_path = pg_catalog, learning, pg_temp;
            """)

    def publish(self, target):
        if not TARGET.fullmatch(target):
            raise MigrationError("Недопустимое имя базы.")
        # Публикация имени не переключает приложение и не выдаёт права на вход.
        self._write("postgres", f"""
            ALTER DATABASE {self.stage} CONNECTION LIMIT -1;
            ALTER DATABASE {self.stage} RENAME TO {target};
        """)
