"""Прогон на семи реальных историях EF. Контейнер одноразовый, без сети и томов установки."""
import json
from pathlib import Path
import subprocess
import tempfile
import time
import unittest
from unittest.mock import patch

from scripts.monolith_migration.broker import TOPICS
from scripts.monolith_migration.commands import Compose, MigrationError, ROOT
from scripts.monolith_migration.migration import Migration
from scripts.monolith_migration.postgres import MODULES, OUTBOX_MODULES


class Fixture(Compose):
    def __init__(self):
        self.postgres = subprocess.check_output([
            "docker", "run", "--rm", "-d", "--network", "none",
            "-e", "POSTGRES_USER=st", "-e", "POSTGRES_PASSWORD=fixture", "postgres:17-alpine",
        ], text=True).strip()

    def close(self):
        subprocess.run(["docker", "rm", "-f", "-v", self.postgres], check=True, stdout=subprocess.DEVNULL)

    def running_writers(self):
        return []

    def container(self, service):
        assert service == "kafka"
        return "fixture"

    def kafka_command(self, container, tool, *args):
        if tool == "kafka-get-offsets":
            return "\n".join(f"{topic}:0:0" for topic in TOPICS)
        return ""

    def sql(self, db, sql):
        return subprocess.check_output([
            "docker", "exec", "-i", self.postgres, "psql", "-XAtq", "-v", "ON_ERROR_STOP=1",
            "-U", "st", "-d", db,
        ], input="SET client_min_messages = warning;\n" + sql, text=True).strip()

    def initialize(self, temp):
        for _ in range(60):
            if not subprocess.run(["docker", "exec", self.postgres, "pg_isready", "-q",
                                   "-h", "127.0.0.1", "-U", "st"]).returncode:
                break
            time.sleep(0.5)
        else:
            raise RuntimeError("Временный PostgreSQL не запустился")
        self.sql("postgres", "CREATE ROLE fixture_reader NOLOGIN;")
        for db in MODULES:
            project, = (ROOT / f"backend/{db}-service").glob("*/*.csproj")
            ddl = temp / f"{db}.sql"
            subprocess.run(["dotnet", "ef", "migrations", "script", "--project", project,
                            "--configuration", "Release", "--no-build", "--output", ddl],
                           cwd=ROOT, check=True, stdout=subprocess.DEVNULL)
            self.sql("postgres", f"CREATE DATABASE {db};")
            self.sql(db, ddl.read_text(encoding="utf-8-sig"))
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
        self.sql("gamification", """
            CREATE SCHEMA hangfire;
            CREATE TABLE hangfire.job (id serial PRIMARY KEY, label text);
            INSERT INTO hangfire.job(label) VALUES ('задание');
        """)


class PostgresTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cluster = Fixture()
        cls.addClassCleanup(cluster.close)
        temp = tempfile.TemporaryDirectory()
        cls.addClassCleanup(temp.cleanup)
        cls.root = Path(temp.name)
        cls.cluster = cluster
        cluster.initialize(cls.root)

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
        sql = self.cluster.sql
        with self.assertRaisesRegex(MigrationError, "уже существует"):
            Migration(self.cluster).prepare(target, self.root / "duplicate")
        self.assertEqual(sql(target, "SELECT has_database_privilege('fixture_reader',current_database(),'CONNECT')"), "f")
        sql("postgres", f"GRANT CONNECT ON DATABASE {target} TO fixture_reader;")
        with self.assertRaisesRegex(MigrationError, "права подключения"):
            job.verify(folder)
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
        sql("postgres", "CREATE DATABASE archive_learning;")
        with (folder / "learning.dump").open("rb") as source:
            self.cluster.postgres_command("pg_restore", ["--single-transaction", "-d", "archive_learning"],
                                          description="Восстановление тестовой копии", source=source, writable=True)
        self.assertEqual(job.pg.fingerprint("learning", "public"), job.pg.fingerprint("archive_learning", "public"))
        manifest = json.loads((folder / "manifest.json").read_text())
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
