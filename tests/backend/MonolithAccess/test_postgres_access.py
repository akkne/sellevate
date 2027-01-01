"""Integration tests in an explicitly named Compose project. No external ports, files or volumes."""
import copy
import json
import os
from pathlib import Path
import secrets
import subprocess
import tempfile
import unittest
from unittest.mock import patch

from infra.tenancy.monolith.__main__ import install, main, migrate, models
from infra.tenancy.monolith.project import Project
from infra.tenancy.monolith.transfer import transfer_receipt
from scripts.monolith_migration.__main__ import project_lock
from scripts.monolith_migration.commands import Compose, MigrationError, ROOT
from scripts.monolith_migration.migration import locked_run, verify_transfer
from scripts.monolith_migration.postgres import MODULES, OUTBOX_MODULES, Postgres
from test_receipt import receipt_folder


COMPOSE = """
services:
  postgres:
    image: postgres:17-alpine
    command: ["postgres", "-c", "max_prepared_transactions=8"]
    tmpfs:
      - /var/lib/postgresql/data:size=512m
    environment:
      POSTGRES_USER: sv
      POSTGRES_PASSWORD: ${TEST_OWNER}
      POSTGRES_DB: postgres
    healthcheck:
      test: ["CMD", "pg_isready", "-h", "postgres", "-U", "sv", "-d", "postgres"]
      interval: 1s
      timeout: 2s
      retries: 25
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
    pull_policy: never
    profiles: [tools]
    command: ["--migrate-only"]
    environment:
      ConnectionStrings__Postgres: Host=postgres;Port=5432;Database=${SELLEVATE_MONOLITH_DB};Username=sv
      ConnectionStrings__PostgresPassword: ${TEST_OWNER}
"""


class PostgresAccessTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        temp = tempfile.TemporaryDirectory()
        cls.addClassCleanup(temp.cleanup)
        cls.folder = Path(temp.name)
        project = "sellevate_access_" + secrets.token_hex(8)
        compose_path = cls.folder / "compose.yaml"
        compose_path.write_text(COMPOSE)
        env = patch.dict(os.environ, {
            "COMPOSE_PROJECT_NAME": project, "COMPOSE_FILE": str(compose_path),
            "SELLEVATE_MONOLITH_DB": "sellevate_monolith_cli", "POSTGRES_USER": "sv",
            "MONOLITH_APP_USER": "sellevate_api_cli", "MONOLITH_SYSTEM_USER": "sellevate_jobs_cli",
            "TEST_OWNER": secrets.token_hex(20), "TEST_APP": secrets.token_hex(20) + ";'\" $ сложный",
            "TEST_JOBS": secrets.token_hex(20) + "=\\",
        })
        env.start()
        cls.addClassCleanup(env.stop)
        compose = ["docker", "compose", "-p", project, "-f", str(compose_path)]
        cls.addClassCleanup(subprocess.run, [*compose, "down"], cwd=cls.folder, check=True, timeout=90)
        subprocess.run([*compose, "up", "-d", "--wait", "postgres"], cwd=cls.folder, check=True, timeout=120)
        cls.project = Project(cls.folder, True)
        cls.original = Postgres(Compose(cls.folder))
        cls.sql("CREATE DATABASE fixture")
        for name in MODULES:
            cls.sql("CREATE DATABASE " + name)
        ddl = []
        for name, model in models().items():
            ddl.append(f'CREATE SCHEMA {name}; CREATE TABLE {name}."__EFMigrationsHistory" ("MigrationId" text);')
            ddl.extend(f"""INSERT INTO {name}."__EFMigrationsHistory" VALUES ('{i}');""" for i in model["migrations"])
            for table in model["tables"]:
                column = "serial" if table == "Users" else "integer"
                ddl.append(f'CREATE TABLE {name}."{table}" (id {column} primary key);')
        ddl.append("""
            CREATE TABLE learning."__MonolithActivation" ("Id" int, "SeedState" text, "SinceUtc" timestamptz);
            INSERT INTO learning."__MonolithActivation" VALUES (1,'complete',now());
            CREATE TABLE identity.previous_users (id serial primary key);
            INSERT INTO identity.previous_users DEFAULT VALUES;
            ALTER TABLE learning."Assignments" ADD COLUMN "OrganizationId" uuid;
            ALTER TABLE learning."Assignments" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE learning."Assignments" FORCE ROW LEVEL SECURITY;
            CREATE POLICY tenant_only ON learning."Assignments" USING (false);
            INSERT INTO learning."Assignments" (id) VALUES (9);
        """)
        cls.sql("\n".join(ddl), "fixture")

    @classmethod
    def sql(cls, sql, db="postgres"):
        return cls.original.command("psql", ["-XAtqw", "-v", "ON_ERROR_STOP=1", "-d", db],
                                    sql=sql, writable=True, description="Изолированная тестовая БД").strip()

    def fixture(self, suffix):
        project = copy.deepcopy(self.project)
        project.database = "sellevate_monolith_" + suffix
        project.users.update(app="sellevate_api_" + suffix, jobs="sellevate_jobs_" + suffix)
        self.sql("CREATE DATABASE " + project.database + " TEMPLATE fixture;")
        return project

    def cli(self, *args, ok=True, **extra):
        result = subprocess.run([ROOT / "scripts/prepare-monolith-access.sh", "--project-dir", self.folder, *args],
                                env={**os.environ, **extra}, capture_output=True, timeout=130, check=False)
        for key in ["TEST_APP", "TEST_JOBS", "TEST_OWNER"]:
            if os.environ[key].encode() in result.stdout + result.stderr:
                self.fail("A credential leaked into the script output")
        if ok != (result.returncode == 0):
            self.fail(f"Unexpected result {result.returncode}: {result.stderr.decode()}")

    def test_cli_and_repeat_do_not_change_either_password(self):
        target = self.fixture("cli")
        self.cli("--check-config")
        self.cli("--check-config", ok=False, MONOLITH_APP_USER="sellevate_api_cli;Host=other")
        self.cli("--apply", "--fresh")

        def signature():
            return self.sql("""SELECT oid, hashtextextended(rolpassword,1)
                FROM pg_authid WHERE rolname IN ('sellevate_api_cli','sellevate_jobs_cli') ORDER BY 1;""")

        before = signature()
        self.assertEqual(len(before.splitlines()), 2)
        install(target, "apply", True, None)
        self.cli("--verify")
        self.cli("--refresh", ok=False, TEST_JOBS="wrong")
        self.assertEqual(signature(), before)
        self.assertEqual(target.query("app", ['SELECT count(*) FROM learning."Assignments"']), "0")
        self.assertEqual(target.query("jobs", ['SELECT count(*) FROM learning."Assignments"']), "1")
        self.assertEqual(target.query("app", ['INSERT INTO identity."Users" DEFAULT VALUES RETURNING id']), "1")
        for user in ("app", "jobs"):
            for statement in (
                'UPDATE learning."__MonolithActivation" SET "SeedState"=\'pending\'',
                'DELETE FROM ai."__EFMigrationsHistory"',
                'SELECT * FROM identity.previous_users',
                "SELECT nextval('identity.previous_users_id_seq')",
                'CREATE TABLE ai.new_table(id int)',
            ):
                with self.assertRaises(MigrationError):
                    target.query(user, [statement])
        target.query("jobs", ["CREATE TABLE hangfire.queue(id serial PRIMARY KEY)"])
        with self.assertRaises(MigrationError):
            target.query("app", ["SELECT * FROM hangfire.queue"])
        install(target, "refresh", False, None)
        self.assertEqual(signature(), before)
        self.assertEqual(self.sql("SELECT count(*) FROM identity.previous_users", target.database), "1")
        self.assertEqual(self.sql("SELECT count(*) FROM pg_namespace WHERE nspname='identity'", "identity"), "0")

    def test_disabled_rls_stops_before_granting_connect(self):
        target = self.fixture("rls")
        self.sql('ALTER TABLE learning."Assignments" DISABLE ROW LEVEL SECURITY', target.database)
        with self.assertRaisesRegex(MigrationError, "RLS"):
            install(target, "apply", True, None)
        self.assertEqual(self.sql("SELECT count(*) FROM pg_roles WHERE rolname IN "
                                  "('sellevate_api_rls','sellevate_jobs_rls')"), "0")

    def transferred(self, suffix):
        target = self.fixture(suffix)
        # Start with exactly the pre-EF projections and extras in a throwaway test database.
        before = [f"REVOKE ALL ON DATABASE {target.database} FROM PUBLIC;", """
            DROP TABLE learning."AssignmentReminderRequests", learning."__MonolithActivation",
                       gamification."CompletedActivities";
            CREATE SCHEMA hangfire;
            CREATE TABLE hangfire.job(id serial PRIMARY KEY, title text);
            INSERT INTO hangfire.job (title) VALUES ('preserved');
            ALTER TABLE company."Companies" ADD COLUMN "raw ""quoted"" data" json;
            INSERT INTO company."Companies" VALUES (1,'{ "z": 7, "a": 1, "z": 2 }');
            INSERT INTO learning."AssignmentProgressRecords" VALUES (1);
            INSERT INTO gamification."UserXpRecords" VALUES (1);
            INSERT INTO gamification."UserAchievements" VALUES (1);
            CREATE TABLE social."extra '$%""table" (label text);
            INSERT INTO social."extra '$%""table" SELECT 'duplicate' FROM generate_series(1,4101);
        """]
        after = ["""
            CREATE TABLE learning."AssignmentReminderRequests" (id int);
            CREATE TABLE gamification."CompletedActivities" (id int);
            CREATE TABLE learning."__MonolithActivation" ("Id" int, "SeedState" text, "SinceUtc" timestamptz);
            INSERT INTO learning."__MonolithActivation" VALUES (1, 'imported', now());
            ALTER TABLE company."Companies" ADD COLUMN "FollowUpClaimId" uuid, ADD COLUMN "FollowUpClaimUntil" timestamptz;
            ALTER TABLE learning."AssignmentProgressRecords" ADD COLUMN "IssuedAt" timestamptz;
            ALTER TABLE gamification."UserXpRecords" ADD COLUMN "ActivityId" uuid,
                ADD COLUMN "StreakDate" date, ADD COLUMN "StreakDayCount" int;
            ALTER TABLE gamification."UserAchievements" ADD COLUMN "ActivityId" uuid;
        """]
        for schema, model in models().items():
            history = f'{schema}."__EFMigrationsHistory"'
            before.append(f"""ALTER TABLE {history} ADD COLUMN "ProductVersion" text DEFAULT '9.0.4';""")
            for migration in model["migrations"][model["minimum"] - 1:]:
                before.append(f"""DELETE FROM {history} WHERE "MigrationId"='{migration}';""")
                after.append(f"""INSERT INTO {history} VALUES ('{migration}');""")
            if schema in OUTBOX_MODULES:
                before.append(f'CREATE TABLE {schema}."OutboxMessages"(id int);')
        self.sql("\n".join(before), target.database)
        source = {s: self.original.fingerprint(target.database, s) for s in [*MODULES, "hangfire"]}
        self.sql("\n".join(f'DROP TABLE {schema}."OutboxMessages";' for schema in OUTBOX_MODULES), target.database)
        # v1 fixture: 4101 identical {"label":"duplicate"} rows, in blocks of 4096 and 5.
        self.assertEqual(source["social"]["rows:extra '$%\"table"],
                         [4101, "7469430e145d4b23591fba3dd786e42e02c5b3839a4489ece0a3859238236cdb"])
        status = self.original.cluster(target.database)
        path = self.folder / suffix
        oid = self.sql(f"SELECT oid FROM pg_database WHERE datname='{target.database}'")
        verifier = receipt_folder(path, target=target.database, system=status["system"], oid=oid,
                                  writes=status["writes"], source=source)
        verify_transfer(path, lambda: verifier)
        return target, path, "\n".join(after)

    def test_first_ddl_checks_real_db_and_holds_both_locks_without_grants(self):
        target, path, _ = self.transferred("preddl")
        with locked_run(path):
            receipt = transfer_receipt(path)
        env = {"SELLEVATE_MONOLITH_DB": target.database, "MONOLITH_APP_USER": target.users["app"],
               "MONOLITH_SYSTEM_USER": target.users["jobs"]}

        def verify_invocation(project, system, oid):
            self.assertEqual(project.path, self.folder.resolve())
            self.assertEqual((system, oid), (receipt["system"], receipt["database_oid"]))
            with self.assertRaises(BlockingIOError), project_lock(self.folder):
                self.fail("project lock was released")
            with self.assertRaises(MigrationError), locked_run(path):
                self.fail("archive lock was released")

        argv = ["access", "--project-dir", str(self.folder), "--migrate", "--from-transfer", str(path)]
        with patch.dict(os.environ, env), patch("sys.argv", argv), \
                patch.object(Project, "run_migrator", autospec=True, side_effect=verify_invocation) as ddl:
            self.assertEqual(main(), 0)
            # Resume a partial migration while CONNECT is still closed.
            self.sql('CREATE TABLE learning."AssignmentReminderRequests" (id int)', target.database)
            self.assertEqual(main(), 0)
            self.assertEqual(ddl.call_count, 2)
            (path / "ai.dump").write_bytes(b"tampered")
            self.assertEqual(main(), 1)
            self.assertEqual(ddl.call_count, 2)
        self.assertEqual(self.sql("SELECT count(*) FROM pg_roles WHERE rolname IN "
                                  "('sellevate_api_preddl','sellevate_jobs_preddl')"), "0")
        self.assertEqual(self.sql("SELECT to_regclass('learning.\"__MonolithActivation\"') IS NULL",
                                  target.database), "t")

    def test_first_ddl_refuses_changed_identity_writes_access_or_connections(self):
        target = self.fixture("closed")
        db = target.database
        self.sql(f"REVOKE ALL ON DATABASE {db} FROM PUBLIC")
        cluster = self.original.cluster(db)
        receipt = {"target": db, "system": cluster["system"], "source_writes": cluster["writes"],
                   "database_oid": self.original.destination_state(db)["oid"]}
        changed = copy.deepcopy(receipt)
        changed["source_writes"]["learning"][0] += 1
        # Isolate the SQL gate. The previous test exercises the actual Compose profile and container checks.
        with patch.object(target, "check_migrator"), patch.object(target, "run_migrator") as ddl:
            for code, invalid in (("имя базы", dict(receipt, target="sellevate_monolith_other")),
                                  ("TARGET", dict(receipt, system="1")),
                                  ("TARGET", dict(receipt, database_oid="1")),
                                  ("SOURCES", changed)):
                with self.subTest(code=code), self.assertRaisesRegex(MigrationError, code):
                    migrate(target, invalid)
            for code, change, undo in (
                ("CONNECT", f"GRANT CONNECT ON DATABASE {db} TO PUBLIC", f"REVOKE CONNECT ON DATABASE {db} FROM PUBLIC"),
                ("CONNECT", f"GRANT CONNECT ON DATABASE {db} TO pg_monitor",
                 f"REVOKE CONNECT ON DATABASE {db} FROM pg_monitor"),
                ("ROLE_COUNT", "CREATE ROLE sellevate_api_closed", "DROP ROLE sellevate_api_closed"),
                ("TARGET", f"CREATE ROLE another_owner; ALTER DATABASE {db} OWNER TO another_owner",
                 f"ALTER DATABASE {db} OWNER TO sv; DROP ROLE another_owner"),
                ("SOURCES", f"ALTER DATABASE {db} SET track_counts = off", f"ALTER DATABASE {db} RESET track_counts"),
            ):
                with self.subTest(change=change):
                    self.sql(change)
                    try:
                        with self.assertRaisesRegex(MigrationError, code):
                            migrate(target, receipt)
                    finally:
                        self.sql(undo)
            for database, code in ((db, "CLIENTS"), ("learning", "SOURCES")):
                with self.subTest(prepared=database):
                    self.sql("BEGIN; SELECT 1; PREPARE TRANSACTION 'held';", database)
                    try:
                        with self.assertRaisesRegex(MigrationError, code):
                            migrate(target, receipt)
                    finally:
                        self.sql("ROLLBACK PREPARED 'held';", database)
                with self.subTest(client=database):
                    with subprocess.Popen(["docker", "exec", "-i", target.container, "psql", "-XAtqw", "-U", "sv",
                                           "-d", database], stdin=subprocess.PIPE, stdout=subprocess.PIPE) as client:
                        client.stdin.write(b"SELECT 1;\n")
                        client.stdin.flush()
                        self.assertEqual(client.stdout.readline().strip(), b"1")
                        with self.assertRaisesRegex(MigrationError, code):
                            migrate(target, receipt)
            ddl.assert_not_called()
            migrate(target, receipt)
            ddl.assert_called_once_with(receipt["system"], receipt["database_oid"])

    def test_import_needs_matching_receipt_frozen_sources_and_the_same_rows(self):
        target, path, after = self.transferred("transfer")
        self.sql(after, target.database)
        with locked_run(path):
            receipt = transfer_receipt(path)
        with self.assertRaisesRegex(MigrationError, "SEED"):
            install(target, "apply", True, None)
        with self.assertRaisesRegex(MigrationError, "OID"):
            install(target, "apply", False, dict(receipt, database_oid="9999999"))
        changed = copy.deepcopy(receipt)
        changed["source_writes"]["ai"][0] += 1
        with self.assertRaisesRegex(MigrationError, "SOURCES"):
            install(target, "apply", False, changed)
        for code, change, undo in (
            ("ROWS", "UPDATE hangfire.job SET title='lost'", "UPDATE hangfire.job SET title='preserved'"),
            ("ROWS", "UPDATE identity.previous_users SET id=2", "UPDATE identity.previous_users SET id=1"),
            ("ROWS", """UPDATE social."extra '$%""table" SET label='other'""",
             """UPDATE social."extra '$%""table" SET label='duplicate'"""),
            ("ROWS", """UPDATE company."Companies" SET "raw ""quoted"" data"='{"z":7,"a":1,"z":2}'""",
             """UPDATE company."Companies" SET "raw ""quoted"" data"='{ "z": 7, "a": 1, "z": 2 }'"""),
            ("ROWS", """UPDATE ai."__EFMigrationsHistory" SET "ProductVersion"='9.0.0'""",
             """UPDATE ai."__EFMigrationsHistory" SET "ProductVersion"='9.0.4'"""),
            ("NEW_DATA", 'UPDATE company."Companies" SET "FollowUpClaimUntil"=now()',
             'UPDATE company."Companies" SET "FollowUpClaimUntil"=NULL'),
            ("NEW_DATA", 'UPDATE learning."AssignmentProgressRecords" SET "IssuedAt"=now()',
             'UPDATE learning."AssignmentProgressRecords" SET "IssuedAt"=NULL'),
            ("NEW_DATA", 'UPDATE gamification."UserXpRecords" SET "StreakDayCount"=5',
             'UPDATE gamification."UserXpRecords" SET "StreakDayCount"=NULL'),
            ("NEW_DATA", 'UPDATE gamification."UserAchievements" SET "ActivityId"=gen_random_uuid()',
             'UPDATE gamification."UserAchievements" SET "ActivityId"=NULL'),
            ("NEW_DATA", 'INSERT INTO learning."AssignmentReminderRequests" VALUES(1)',
             'DELETE FROM learning."AssignmentReminderRequests"'),
            ("NEW_DATA", 'INSERT INTO gamification."CompletedActivities" VALUES(1)',
             'DELETE FROM gamification."CompletedActivities"'),
            ("NEW_DATA", """INSERT INTO learning."__MonolithActivation" VALUES (2,'imported',now())""",
             'DELETE FROM learning."__MonolithActivation" WHERE "Id"=2'),
            ("SEQUENCE", "SELECT setval('hangfire.job_id_seq', 7, true)", "SELECT setval('hangfire.job_id_seq',1,true)"),
            ("SEQUENCE", "SELECT setval('identity.previous_users_id_seq', 1, false)",
             "SELECT setval('identity.previous_users_id_seq', 1, true)"),
            ("INVENTORY", "ALTER TABLE identity.previous_users RENAME TO gone",
             "ALTER TABLE identity.gone RENAME TO previous_users"),
        ):
            with self.subTest(change=change):
                self.sql(change, target.database)
                try:
                    with self.assertRaisesRegex(MigrationError, "TRANSFER_" + code):
                        install(target, "apply", False, receipt)
                finally:
                    self.sql(undo, target.database)
        self.assertEqual(self.sql("SELECT count(*) FROM pg_roles WHERE rolname IN "
                                  "('sellevate_api_transfer','sellevate_jobs_transfer')"), "0")
        install(target, "apply", False, receipt)
        install(target, "apply", False, receipt)
        self.assertEqual(target.query("jobs", ["SELECT title FROM hangfire.job"]), "preserved")
        with self.assertRaises(MigrationError):
            target.query("app", ["SELECT title FROM hangfire.job"])
        self.sql("UPDATE hangfire.job SET title='started'", target.database)
        with self.assertRaisesRegex(MigrationError, "TRANSFER_ROWS"):
            install(target, "apply", False, receipt)
        install(target, "verify", False, None)

    def test_bad_column_grant_rolls_back_creation_and_connect(self):
        target = self.fixture("atomic")
        self.sql('GRANT UPDATE("SeedState") ON learning."__MonolithActivation" TO PUBLIC', target.database)
        with self.assertRaisesRegex(MigrationError, "TABLE_RIGHTS"):
            install(target, "apply", True, None)
        self.assertEqual(self.sql("SELECT count(*) FROM pg_roles WHERE rolname IN "
                                  "('sellevate_api_atomic','sellevate_jobs_atomic')"), "0")
        self.assertEqual(self.sql("SELECT to_regnamespace('hangfire') IS NULL", target.database), "t")
        self.assertEqual(self.sql("SELECT datacl IS NULL FROM pg_database WHERE datname=current_database()",
                                  target.database), "t")

    def test_pending_bootstrap_or_partial_foreign_role_stops_before_writing(self):
        target = self.fixture("partial")
        self.sql('UPDATE learning."__MonolithActivation" SET "SeedState"=\'pending\'', target.database)
        with self.assertRaisesRegex(MigrationError, "SEED"):
            install(target, "apply", True, None)
        self.sql('UPDATE learning."__MonolithActivation" SET "SeedState"=\'complete\'', target.database)
        self.sql("CREATE ROLE sellevate_api_partial NOLOGIN")
        with self.assertRaisesRegex(MigrationError, "пара ролей"):
            install(target, "apply", True, None)
        self.assertEqual(self.sql("SELECT rolcanlogin FROM pg_roles WHERE rolname='sellevate_api_partial'"), "f")

    def test_refresh_grants_only_compatible_schema_and_existing_marked_roles(self):
        target = self.fixture("update")
        db = target.database
        with self.assertRaises(MigrationError):
            install(target, "refresh", False, None)
        install(target, "apply", True, None)
        self.sql('REVOKE INSERT ON company."Companies" FROM sellevate_api_update', db)
        with self.assertRaisesRegex(MigrationError, "TABLE_RIGHTS"):
            install(target, "verify", False, None)
        install(target, "refresh", False, None)
        self.sql("""DELETE FROM gamification."__EFMigrationsHistory"
                    WHERE "MigrationId" LIKE '%LinkActivityRewards';""", db)
        install(target, "check", False, None)
        with self.assertRaisesRegex(MigrationError, "MIGRATIONS"):
            install(target, "refresh", False, None)
        self.sql("""INSERT INTO gamification."__EFMigrationsHistory" VALUES ('future');""", db)
        with self.assertRaisesRegex(MigrationError, "MIGRATIONS"):
            install(target, "check", False, None)

    def test_existing_roles_with_extra_membership_or_foreign_marker_are_refused(self):
        target = self.fixture("membership")
        install(target, "apply", True, None)
        self.sql("GRANT pg_monitor TO sellevate_jobs_membership")
        with self.assertRaisesRegex(MigrationError, "ROLE"):
            install(target, "refresh", False, None)
        self.sql("REVOKE pg_monitor FROM sellevate_jobs_membership; COMMENT ON ROLE sellevate_api_membership IS 'other'")
        with self.assertRaisesRegex(MigrationError, "ROLE"):
            install(target, "apply", True, None)
        self.assertEqual(self.sql("SELECT shobj_description(oid,'pg_authid') FROM pg_roles "
                                  "WHERE rolname='sellevate_api_membership'"), "other")
