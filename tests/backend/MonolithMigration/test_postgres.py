"""Перенос семи прежних баз и запуск EF в изолированном проекте с одноразовым PostgreSQL."""
import json
import os
from pathlib import Path
import secrets
import shutil
import subprocess
import tempfile
import unittest
from unittest.mock import patch

from legacy_snapshot import FIXTURES, module_migrations
from scripts.monolith_migration.broker import TOPICS
from scripts.monolith_migration.commands import Compose, MigrationError, ROOT
from scripts.monolith_migration.migration import Migration, digest, locked_run, verified_run
from scripts.monolith_migration.postgres import MODULES, OUTBOX_MODULES


HOST = ROOT / "backend/host/Sellevate.Api/bin/Release/net9.0"
COMPOSE = """
services:
  postgres:
    image: postgres:17-alpine
    # После загрузки фикстур autoanalyze меняет pg_statistic и счётчики записи во время сверки.
    command: ["postgres", "-c", "autovacuum=off"]
    environment:
      POSTGRES_USER: st
      POSTGRES_DB: postgres
      POSTGRES_PASSWORD: ${TEST_OWNER}
    tmpfs:
      - /var/lib/postgresql/data:size=1536m
    ports:
      - "127.0.0.1::5432"
    healthcheck:
      test: ["CMD", "pg_isready", "-h", "127.0.0.1", "-U", "st", "-d", "postgres"]
      interval: 1s
      timeout: 2s
      retries: 45
"""


class Fixture(Compose):
    # Только брокер имитируем пустыми разделами. Копии, проверку прав и миграции выполняем по-настоящему.
    def container(self, service):
        return "fixture" if service == "kafka" else super().container(service)

    def kafka_command(self, container, tool, *args):
        if tool == "kafka-get-offsets":
            return "\n".join(f"{topic}:0:0" for topic in TOPICS)
        return ""

    def sql(self, db, sql):
        return subprocess.check_output([
            "docker", "exec", "-i", self.postgres, "psql", "-XAtq", "-v", "ON_ERROR_STOP=1",
            "-U", "st", "-d", db,
        ], input="SET client_min_messages = warning;\n" + sql, text=True).strip()

    def initialize(self):
        self.sql("postgres", "CREATE ROLE fixture_reader NOLOGIN;")
        for db in MODULES:
            self.sql("postgres", f"CREATE DATABASE {db};")
            self.sql(db, (FIXTURES / f"{db}.sql").read_text(encoding="utf-8"))
            self.sql(db, f"""
                CREATE TABLE "SameName" (id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    label text, data jsonb, file bytea);
                INSERT INTO "SameName" (label, data, file)
                    SELECT CASE WHEN i % 2 = 1 THEN E'Пример {db} 🧪\\n"public"."Foo"' ELSE NULL END,
                           jsonb_build_object('id', i), decode('a082', 'hex')
                    FROM generate_series(1, 4100) AS i;
                GRANT USAGE ON SCHEMA public TO fixture_reader;
                GRANT SELECT ON ALL TABLES IN SCHEMA public TO fixture_reader;
                ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT ON TABLES TO fixture_reader;
                ALTER TABLE "SameName" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "SameName" FORCE ROW LEVEL SECURITY;
                CREATE POLICY restricted ON "SameName" FOR SELECT TO fixture_reader USING (id = 1);
            """)
            if db in OUTBOX_MODULES:
                self.sql(db, """
                    INSERT INTO "OutboxMessages" ("Id","Topic","PartitionKey","Payload","OccurredAt","DispatchedAt")
                    VALUES (gen_random_uuid(),'fixture','one','{}',now(),now());
                """)
        self.sql("identity", """
            INSERT INTO "Users" ("Id","Email","DisplayName","CreatedAt","Role")
            VALUES ('10000000-0000-0000-0000-000000000001','learner@example.test','Ученик',now(),0);
        """)
        self.sql("learning", """
            -- На части установок отдельные индексы были добавлены вне EF.
            CREATE INDEX CONCURRENTLY "IX_Skills_OrganizationId_Stage" ON "Skills" ("OrganizationId","Stage");
            INSERT INTO "Exercises" ("Id","LessonId","Type","OrderInLesson","SerializedContent","CreatedAt","UpdatedAt")
            SELECT gen_random_uuid(),"Id",'choose_option',1,
                '{"question":"Контроль","options":[{"text":"Да","is_correct":true},{"text":"Нет","is_correct":false}]}',
                now(),now() FROM "Lessons" WHERE "CoursePosition" IS NOT NULL;
            INSERT INTO "UserExerciseAttempts"
                ("Id","UserId","OrganizationId","ExerciseId","SerializedAnswer","IsCorrect","Score","AttemptedAt")
            SELECT gen_random_uuid(),'10000000-0000-0000-0000-000000000001','20000000-0000-0000-0000-000000000002',
                "Id",'{"answer":1}',true,93,now() FROM "Exercises" ORDER BY "Id" LIMIT 1;
        """)
        self.sql("gamification", """
            INSERT INTO "UserXpRecords" ("Id","UserId","OrganizationId","Amount","Source","EarnedAt")
            VALUES (gen_random_uuid(),'10000000-0000-0000-0000-000000000001','20000000-0000-0000-0000-000000000002',
                    123,'fixture',now());
            CREATE SCHEMA hangfire;
            CREATE TABLE hangfire.job (id serial PRIMARY KEY, label text);
            INSERT INTO hangfire.job(label) VALUES ('задание');
        """)


class PostgresTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        temp = tempfile.TemporaryDirectory()
        cls.addClassCleanup(temp.cleanup)
        cls.root = Path(temp.name)
        project = cls.root / "project"
        project.mkdir()
        name = "sellevate_transfer_" + secrets.token_hex(8)
        path = project / "compose.yaml"
        path.write_text(COMPOSE)
        env = patch.dict(os.environ, COMPOSE_PROJECT_NAME=name, COMPOSE_FILE=str(path),
                         TEST_OWNER=secrets.token_hex(20))
        env.start()
        cls.addClassCleanup(env.stop)
        compose = ["docker", "compose", "-p", name, "-f", path]
        cls.addClassCleanup(subprocess.run, [*compose, "down"], cwd=project, check=True, timeout=90)
        subprocess.run([*compose, "up", "-d", "--wait", "postgres"], cwd=project, check=True, timeout=120)
        address = subprocess.check_output([*compose, "port", "postgres", "5432"], cwd=project, text=True)
        host, port = address.strip().rsplit(":", 1)
        if host != "127.0.0.1":
            raise RuntimeError("Тестовый PostgreSQL должен слушать только IPv4 loopback.")
        cls.port = int(port)
        cls.cluster = Fixture(project)
        cls.cluster.initialize()

    def run_host(self, target, *, seed=False, error=None, receipt=None):
        # Не наследуем строки подключения, секреты и провайдеры рабочей установки.
        env = {key: os.environ[key] for key in ("HOME", "PATH", "DOTNET_ROOT", "DOTNET_CLI_HOME", "TMPDIR")
               if key in os.environ}
        env.update(
            ASPNETCORE_ENVIRONMENT="Production",
            ConnectionStrings__Postgres=f"Host=127.0.0.1;Port={self.port};Database={target};Username=st",
            ConnectionStrings__PostgresPassword=os.environ["TEST_OWNER"],
            Logging__Loki__Url="", BackgroundJobs__Enabled="false", UpstreamWarmup__Enabled="false",
            Database__AllowCreate=str(seed).lower(), Database__Seed=str(seed).lower(),
            SuperAdmin__Email="admin@example.test", SuperAdmin__Password="INJECTED_FROM_ENV",
            SuperAdmin__DisplayName="Администратор",
        )
        if receipt is not None:
            env.update(Database__TransferSystemId=receipt["system"], Database__TransferDatabaseOid=receipt["database_oid"])
        # Ожидаемые отказы хоста не должны оставлять дампы процесса на машине разработчика и в CI.
        result = subprocess.run(["sh", "-c", "ulimit -c 0; exec dotnet Sellevate.Api.dll --migrate-only"],
                                cwd=HOST, env=env, text=True, timeout=120,
                                stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        if error is None:
            self.assertEqual(result.returncode, 0, result.stdout[-2400:])
        else:
            self.assertNotEqual(result.returncode, 0)
            self.assertIn(error, result.stdout)

    def test_host_preflight_migration_and_repeat(self):
        job = Migration(self.cluster)
        sql = self.cluster.sql
        target = "sellevate_monolith_release"
        folder = job.prepare(target, self.root / "release")
        self.assertFalse((folder / "verified.json").exists())
        job.verify(folder)
        with locked_run(folder):
            receipt = verified_run(folder)
        status = job.pg.cluster(target)
        self.assertEqual(receipt["target"], target)
        self.assertEqual(receipt["system"], status["system"])
        self.assertEqual(receipt["database_oid"], job.pg.destination_state(target)["oid"])
        self.assertEqual(receipt["source_writes"], status["writes"])
        self.assertEqual(receipt["manifest_sha256"], digest(folder / "manifest.json"))

        # Последний SQL-модуль с неизвестной миграцией обязан остановить DDL ещё до первой схемы.
        incompatible = "sellevate_monolith_incompatible"
        sql("postgres", f"CREATE DATABASE {incompatible} TEMPLATE {target};")
        sql(incompatible, """INSERT INTO social."__EFMigrationsHistory" VALUES ('99999999999999_Future','10.0');""")
        before = job.pg.snapshot(incompatible)
        self.run_host(incompatible, error="Incompatible social schema")
        self.assertEqual(job.pg.snapshot(incompatible), before)

        imported = job.pg.snapshot(target)
        indexes = """SELECT indexname FROM pg_indexes WHERE schemaname='learning'
                     AND tablename='Skills' AND indexname LIKE 'IX_Skills_%'"""
        initial = set(sql(target, indexes).splitlines())
        self.assertIn("IX_Skills_OrganizationId_Stage", initial)
        self.assertIn("IX_Skills_IconicName", initial)
        self.assertNotIn("IX_Skills_IconicName_Global", initial)
        self.assertNotIn("IX_Skills_OrganizationId_IconicName", initial)
        seed_failure = "Refusing to seed a transferred or unrecognized database."
        self.run_host(target, seed=True, error=seed_failure)
        self.assertEqual(job.pg.snapshot(target), imported)
        self.run_host(target, error="A verified transfer is required")
        for field in ("system", "database_oid"):
            self.run_host(target, receipt={**receipt, field: "0"}, error="does not match the verified transfer target")
        self.assertEqual(job.pg.snapshot(target), imported)
        self.run_host(target, receipt=receipt)
        current = job.pg.snapshot(target)
        self.assertEqual(current["hangfire"], imported["hangfire"])
        migrated_indexes = set(sql(target, indexes).splitlines())
        self.assertNotIn("IX_Skills_IconicName", migrated_indexes)
        self.assertLessEqual({
            "IX_Skills_OrganizationId_Stage", "IX_Skills_OrganizationId_IconicName", "IX_Skills_IconicName_Global",
        }, migrated_indexes)
        for module in MODULES:
            history = sql(target, f'SELECT "MigrationId" FROM {module}."__EFMigrationsHistory" '
                          'ORDER BY "MigrationId" COLLATE "C"')
            self.assertEqual(history.splitlines(), module_migrations(ROOT, module), module)
            for key, fingerprint in imported[module].items():
                if key.startswith("rows:") and key not in ("rows:__EFMigrationsHistory", "rows:UserXpRecords"):
                    self.assertEqual(current[module][key], fingerprint, f"{module}.{key}")

        # В записи XP появились три новых поля. Сопоставляем все прежние значения и новые NULL.
        xp = json.loads(sql(target, 'SELECT row_to_json(x) FROM gamification."UserXpRecords" x'))
        for name in ("ActivityId", "StreakDate", "StreakDayCount"):
            self.assertIsNone(xp.pop(name))
        self.assertEqual(xp, json.loads(sql("gamification", 'SELECT row_to_json(x) FROM "UserXpRecords" x')))
        self.assertEqual(sql(target, 'SELECT "SeedState" FROM learning."__MonolithActivation"'), "imported")
        self.assertEqual(sql(target, 'SELECT count(*) FROM learning."Lessons" WHERE "CoursePosition" IS NOT NULL'), "20")
        self.assertEqual(sql(target, """
            SELECT u."Email", a."Score", x."Amount"
            FROM identity."Users" u JOIN learning."UserExerciseAttempts" a ON a."UserId"=u."Id"
            JOIN gamification."UserXpRecords" x ON x."UserId"=u."Id" AND x."OrganizationId"=a."OrganizationId"
        """), "learner@example.test|93|123")
        self.run_host(target)
        self.assertEqual(job.pg.snapshot(target), current)
        self.run_host(target, seed=True, error=seed_failure)
        self.assertEqual(job.pg.snapshot(target), current)
        self.assertEqual(job.pg.snapshot(), json.loads((folder / "manifest.json").read_text())["source"])

        # The real access command must re-check the verified rows after EF, before CONNECT.
        # Only the existing tmpfs postgres is running. The two profiles below supply its DSNs.
        overlay = self.cluster.project_dir / "access.yaml"
        overlay.write_text("""
services:
  api:
    image: postgres:17-alpine
    environment:
      Database__RequireRestrictedRole: "true"
      Database__Initialize: "false"
      Database__AllowCreate: "false"
      Database__Seed: "false"
      ConnectionStrings__Postgres: Host=postgres;Port=5432;Database=${SELLEVATE_MONOLITH_DB};Username=${MONOLITH_APP_USER}
      ConnectionStrings__PostgresPassword: ${TEST_APP}
      ConnectionStrings__PostgresSystem: Host=postgres;Port=5432;Database=${SELLEVATE_MONOLITH_DB};Username=${MONOLITH_SYSTEM_USER}
      ConnectionStrings__PostgresSystemPassword: ${TEST_JOBS}
  migrate:
    image: postgres:17-alpine
    profiles: [tools]
    environment:
      ConnectionStrings__Postgres: Host=postgres;Port=5432;Database=${SELLEVATE_MONOLITH_DB};Username=st
      ConnectionStrings__PostgresPassword: ${TEST_OWNER}
""")
        env = dict(os.environ, COMPOSE_FILE=os.environ["COMPOSE_FILE"] + os.pathsep + str(overlay),
                   SELLEVATE_MONOLITH_DB=target, MONOLITH_APP_USER="sellevate_api_release",
                   MONOLITH_SYSTEM_USER="sellevate_jobs_release", POSTGRES_USER="st",
                   TEST_APP=secrets.token_hex(20), TEST_JOBS=secrets.token_hex(20))

        def grant():
            return subprocess.run([ROOT / "scripts/prepare-monolith-access.sh", "--project-dir",
                                   self.cluster.project_dir, "--apply", "--from-transfer", folder],
                                  env=env, text=True, capture_output=True, timeout=120)

        verified = digest(folder / "verified.json")
        sql(target, """UPDATE gamification."UserXpRecords" SET "Amount"=124 WHERE "Source"='fixture'""")
        rejected = grant()
        self.assertNotEqual(rejected.returncode, 0)
        self.assertIn("TRANSFER_ROWS", rejected.stderr)
        self.assertEqual(sql(target, "SELECT count(*) FROM pg_roles WHERE rolname IN "
                                      "('sellevate_api_release','sellevate_jobs_release')"), "0")
        self.assertEqual(job.pg.destination_state(target)["oid"], receipt["database_oid"])
        self.assertEqual(digest(folder / "verified.json"), verified)
        sql(target, """UPDATE gamification."UserXpRecords" SET "Amount"=123 WHERE "Source"='fixture'""")
        granted = grant()
        self.assertEqual(granted.returncode, 0, granted.stderr)
        self.assertEqual(sql(target, """SET ROLE sellevate_jobs_release;
                      SELECT "Amount" FROM gamification."UserXpRecords" WHERE "Source"='fixture'"""), "123")
        self.assertEqual(sql(target, """SELECT has_table_privilege('sellevate_api_release',
                           'learning."SameName"', 'SELECT')"""), "f")
        self.assertEqual(job.pg.snapshot(), json.loads((folder / "manifest.json").read_text())["source"])

    def test_interrupted_first_seed_can_retry_without_creating_accounts(self):
        target = "sellevate_monolith_fresh"
        # Заведомо не задан пароль. На новой базе хост должен дойти до создания первого администратора
        # и разрешить повторную попытку, сохранив метку pending и уже применённые миграции.
        failure = "Set the initial administrator credentials before seeding."
        self.run_host(target, seed=True, error=failure)
        pg = Migration(self.cluster).pg
        before = pg.snapshot(target)
        self.assertEqual(self.cluster.sql(target, 'SELECT "SeedState" FROM learning."__MonolithActivation"'), "pending")
        self.assertEqual(before["identity"]["rows:Users"][0], 0)
        self.run_host(target, seed=True, error=failure)
        self.assertEqual(pg.snapshot(target), before)

    def test_write_with_unchanged_values_stops_copy(self):
        job = Migration(self.cluster)
        target = "sellevate_monolith_changed"
        initial = job.pg.cluster(target)
        report = {"target": target, "system": initial["system"]}
        before = job.pg.fingerprint("ai", "public")
        self.cluster.sql("ai", 'UPDATE "SameName" SET label=label WHERE id=2;')
        self.assertEqual(job.pg.fingerprint("ai", "public"), before)
        with self.assertRaisesRegex(MigrationError, "менялись данные или статистика"):
            job.check_offline(report, initial["writes"])

    def test_partial_restore_never_receives_destination_name(self):
        job = Migration(self.cluster)
        target = "sellevate_monolith_partial"
        before = job.pg.snapshot()
        restore = job.pg.import_schema

        def fail_second(db, path):
            if db == "organization":
                raise MigrationError("тестовый обрыв")
            restore(db, path)

        with patch.object(job.pg, "import_schema", side_effect=fail_second), \
                self.assertRaisesRegex(MigrationError, "тестовый обрыв"):
            job.prepare(target, self.root / "failed")
        self.assertFalse(job.pg.cluster(target)["exists"])
        self.assertEqual(before, job.pg.snapshot())
        self.assertEqual(len(list((self.root / "failed").glob("*/*.dump"))), 7)
        self.assertFalse(list((self.root / "failed").glob("*/complete.json")))

    def test_pending_outbox_prevents_copy(self):
        self.cluster.sql("learning", 'UPDATE "OutboxMessages" SET "DispatchedAt"=NULL;')
        try:
            with self.assertRaisesRegex(MigrationError, "неотправленные"):
                Migration(self.cluster).prepare("sellevate_monolith_pending", self.root / "pending")
            self.assertFalse((self.root / "pending").exists())
        finally:
            self.cluster.sql("learning", 'UPDATE "OutboxMessages" SET "DispatchedAt"="OccurredAt";')

    def test_unknown_trigger_and_an_unqualified_function_stop_the_copy(self):
        pg = Migration(self.cluster).pg
        sql = self.cluster.sql
        sql("identity", """
            CREATE FUNCTION check_users() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN PERFORM 1 FROM "Users" LIMIT 1; RETURN NEW; END;
            $$;
            CREATE TRIGGER custom_lookup BEFORE UPDATE ON "Users" FOR EACH ROW EXECUTE FUNCTION check_users();
        """)
        try:
            with self.assertRaisesRegex(MigrationError, "функции и триггеры"):
                pg.inspect_source("identity")
        finally:
            sql("identity", 'DROP TRIGGER custom_lookup ON "Users"; DROP FUNCTION check_users();')

    def test_inherited_table_requires_review_before_reading_parent_rows(self):
        pg = Migration(self.cluster).pg
        sql = self.cluster.sql
        sql("identity", 'CREATE TABLE users_archive () INHERITS ("Users");')
        try:
            with self.assertRaisesRegex(MigrationError, "inheritance"):
                pg.inspect_source("identity")
        finally:
            sql("identity", 'DROP TABLE users_archive;')

    def test_incompatible_history_or_extra_schema_requires_review(self):
        pg = Migration(self.cluster).pg
        sql = self.cluster.sql
        sql("social", """INSERT INTO "__EFMigrationsHistory" VALUES ('future', '10.0');""")
        try:
            with self.assertRaisesRegex(MigrationError, "история EF"):
                pg.inspect_source("social")
        finally:
            sql("social", """DELETE FROM "__EFMigrationsHistory" WHERE "MigrationId"='future';""")
        sql("social", "CREATE SCHEMA other;")
        try:
            with self.assertRaisesRegex(MigrationError, "other"):
                pg.inspect_source("social")
        finally:
            sql("social", "DROP SCHEMA other;")

    def test_restore_access_backup_and_drift(self):
        job = Migration(self.cluster)
        target = "sellevate_monolith"
        folder = job.prepare(target, self.root / "complete")
        job.verify(folder)
        damaged = shutil.copytree(folder, self.root / "damaged")
        with (damaged / "identity.dump").open("ab") as archive:
            archive.write(b"corruption")
        with locked_run(damaged), self.assertRaisesRegex(MigrationError, "сумма архива identity"):
            verified_run(damaged)
        with self.assertRaisesRegex(MigrationError, "сумма архива identity"):
            job.verify(damaged)
        self.assertFalse((damaged / "verified.json").exists())
        self.assertTrue((folder / "verified.json").is_file())
        sql = self.cluster.sql
        with self.assertRaisesRegex(MigrationError, "уже существует"):
            Migration(self.cluster).prepare(target, self.root / "duplicate")
        self.assertEqual(sql(target, "SELECT has_database_privilege('fixture_reader',current_database(),'CONNECT')"), "f")
        sql("postgres", f"GRANT CONNECT ON DATABASE {target} TO fixture_reader;")
        with self.assertRaisesRegex(MigrationError, "права подключения"):
            job.verify(folder)
        self.assertFalse((folder / "verified.json").exists())
        sql("postgres", f"REVOKE CONNECT ON DATABASE {target} FROM fixture_reader;")
        self.assertEqual(sql(target, "SELECT count(*) FROM pg_class WHERE relname='OutboxMessages'"), "0")
        for db in OUTBOX_MODULES:
            self.assertEqual(sql(db, 'SELECT count(*) FROM "OutboxMessages"'), "1")
        for db in MODULES:
            self.assertEqual(sql(target, f'SET ROLE fixture_reader; SELECT count(*) FROM {db}."SameName"'), "1")
            self.assertEqual(sql(target, f'SELECT count(*) FROM {db}."SameName"'), "4100")
        self.assertEqual(sql(target, "SELECT label FROM hangfire.job"), "задание")
        # Вызов из транзакции другого модуля с посторонним search_path.
        sql(target, """
            BEGIN;
            SET LOCAL search_path = company;
            DO $test$
            DECLARE version_id uuid := gen_random_uuid(); org_id uuid := gen_random_uuid();
            BEGIN
                INSERT INTO learning."ProgramVersions"
                    ("Id","OrganizationId","VersionNumber","Status","CreatedAt","PublishedAt")
                VALUES (version_id, org_id, 1, 'published', now(), now());
                BEGIN
                    INSERT INTO learning."ProgramItems"
                    ("Id","OrganizationId","ProgramVersionId","SkillId","LessonId","LessonVersionId","OrderIndex")
                    VALUES (gen_random_uuid(),org_id,version_id,gen_random_uuid(),gen_random_uuid(),gen_random_uuid(),1);
                    RAISE EXCEPTION 'trigger did not reject the write';
                EXCEPTION WHEN raise_exception THEN
                    IF sqlerrm NOT LIKE '%structure is frozen%' THEN RAISE; END IF;
                END;
            END $test$;
            ROLLBACK;
        """)
        # Полный архив восстанавливается отдельно, в том числе с отправленными сообщениями.
        manifest = json.loads((folder / "manifest.json").read_text())
        for db in MODULES:
            archive_db = f"archive_{db}"
            sql("postgres", f"CREATE DATABASE {archive_db};")
            with (folder / f"{db}.dump").open("rb") as source:
                self.cluster.postgres_command("pg_restore", ["--single-transaction", "--exit-on-error", "-d", archive_db],
                                              description="Восстановление тестовой копии", source=source, writable=True)
            self.assertEqual(job.pg.fingerprint(db, "public"), job.pg.fingerprint(archive_db, "public"), db)
        self.assertEqual(job.pg.fingerprint("archive_gamification", "hangfire"), manifest["source"]["hangfire"])
        self.assertEqual(manifest["source"]["learning"]["rows:SameName"][0], 4100)
        sql(target, """UPDATE learning."SameName" SET label='изменено' WHERE id=2""")
        with self.assertRaisesRegex(MigrationError, "rows:SameName"):
            job.verify(folder)
        sql(target, 'UPDATE learning."SameName" SET label=NULL WHERE id=2')
        sql("company", """UPDATE "SameName" SET label='после копии' WHERE id=2""")
        try:
            with self.assertRaisesRegex(MigrationError, "источника изменилось"):
                job.verify(folder)
        finally:
            sql("company", 'UPDATE "SameName" SET label=NULL WHERE id=2')
        with (folder / "manifest.json").open("a") as manifest_file:
            manifest_file.write("\n")
        with self.assertRaisesRegex(MigrationError, "сумма описи"):
            job.verify(folder)
