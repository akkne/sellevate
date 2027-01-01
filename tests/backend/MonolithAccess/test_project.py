import copy
import subprocess
import unittest
from unittest.mock import Mock, patch

from infra.tenancy.monolith.__main__ import models
from infra.tenancy.monolith.project import interpolation_names, profile, Project, REVISION
from scripts.monolith_migration.commands import MigrationError, ROOT
from scripts.monolith_migration.postgres import MODULES


class ProjectTests(unittest.TestCase):
    def setUp(self):
        dsn = "Host=postgres;Port=5432;Database=sellevate_monolith;Username="
        self.settings = {
            "postgres": {"environment": {"POSTGRES_USER": "st", "POSTGRES_PASSWORD": "owner-credential"}},
            "migrate": {"environment": {
                "ConnectionStrings__Postgres": dsn + "st",
                "ConnectionStrings__PostgresPassword": "owner-credential",
            }},
            "api": {"environment": {
                "ConnectionStrings__Postgres": dsn + "sellevate_api",
                "ConnectionStrings__PostgresSystem": dsn + "sellevate_jobs",
                "ConnectionStrings__PostgresPassword": "password $; ' \\",
                "ConnectionStrings__PostgresSystemPassword": "different jobs password",
                "Database__Initialize": "false", "Database__AllowCreate": "false",
                "Database__Seed": "false", "Database__RequireRestrictedRole": "true",
            }},
        }

    def test_current_ef_snapshots_include_only_business_tables(self):
        schemas = models()
        self.assertEqual(schemas.keys(), MODULES.keys())
        for name, schema in schemas.items():
            baseline = set(MODULES[name]["tables"]) - {"OutboxMessages"}
            self.assertTrue(baseline.issubset(schema["tables"]))
            self.assertNotIn("OutboxMessages", schema["tables"])
        self.assertIn("CompletedActivities", schemas["gamification"]["tables"])
        self.assertIn("AssignmentReminderRequests", schemas["learning"]["tables"])

    def test_bad_target_or_credential_cannot_reach_psql(self):
        settings = self.settings["api"]["environment"]
        for key, value in [
            ("ConnectionStrings__Postgres", settings["ConnectionStrings__Postgres"] + ";Database=identity"),
            ("ConnectionStrings__Postgres", settings["ConnectionStrings__Postgres"].replace("sellevate_monolith", "ai")),
            ("ConnectionStrings__PostgresSystem", settings["ConnectionStrings__PostgresSystem"] + ";Password=p"),
            ("ConnectionStrings__PostgresSystem", settings["ConnectionStrings__PostgresSystem"].replace("jobs", "app")),
            ("ConnectionStrings__PostgresMigrations", "Host=postgres;Username=owner"),
            ("connectionstrings__postgresmigrations", "Host=other;Username=owner"),
            ("ConnectionStrings:PostgresSystem", "Host=other;Username=system"),
            ("ConnectionStrings__PostgresPassword", "owner-credential"),
            ("ConnectionStrings__PostgresPassword", "CHANGE_ME"),
            ("ConnectionStrings__PostgresPassword", "abc\nunexpected"),
            ("ConnectionStrings__PostgresPassword", ""),
            ("Database__RequireRestrictedRole", "false"),
            ("Database__AllowCreate", "true"),
        ]:
            with self.subTest(key=key):
                bad = copy.deepcopy(self.settings)
                bad["api"]["environment"][key] = value
                with self.assertRaises(MigrationError):
                    profile(bad)

    def test_raw_compose_substitutions_cannot_add_connection_parameters(self):
        for key in ("MONOLITH_APP_USER", "MONOLITH_SYSTEM_USER", "POSTGRES_USER", "SELLEVATE_MONOLITH_DB"):
            for value in ("sellevate_api;Host=other", "sellevate_jobs;Username=owner",
                          "sellevate_monolith;Password=secret", "a" * 64):
                with self.subTest(key=key, value=value), self.assertRaises(MigrationError):
                    interpolation_names(f"{key}={value}")

    def test_only_the_script_can_bind_the_transfer_target(self):
        for key in ("Database__TransferSystemId", "database:transferdatabaseoid",
                    "ASPNETCORE_Database__TransferDatabaseOid", "DOTNET_Database:TransferSystemId"):
            with self.subTest(key=key), self.assertRaises(MigrationError):
                interpolation_names(key + "=123")
        for service in ("migrate", "api"):
            for key in ("Database__TransferSystemId", "database:transferdatabaseoid",
                        "ASPNETCORE_Database__TransferDatabaseOid", "DOTNET_Database:TransferSystemId",
                        "CUSTOMCONNSTR_Postgres", "DOTNET_ConnectionStrings__PostgresMigrations"):
                with self.subTest(service=service, key=key), self.assertRaises(MigrationError):
                    bad = copy.deepcopy(self.settings)
                    bad[service]["environment"][key] = "123"
                    profile(bad)

    def migrator(self):
        project = Project.__new__(Project)
        project.path = ROOT
        project.container = "container"
        project.address = "172.20.0.2"
        project.database, project.users, project._passwords = profile(self.settings)
        services = copy.deepcopy(self.settings)
        services["migrate"].update(image="api:version", command=["--migrate-only"],
                                   networks={"default": {}}, pull_policy="never")
        services["api"].update(image="api:version", build={"labels": {REVISION: "version"}})
        project._config = {"name": "project", "services": services}
        return project

    def test_migrator_requires_the_same_local_image_and_command(self):
        for change in ({"image": "api:old"}, {"command": []},
                       {"command": ["--migrate-only", "--Database:Seed=true"]}, {"entrypoint": ["sh"]},
                       {"build": {"context": "/other"}}, {"pull_policy": "always"},
                       {"networks": {"other": {}}}, {"extra_hosts": ["postgres:172.20.1.1"]}):
            with self.subTest(change=change):
                project = self.migrator()
                project._config["services"]["migrate"].update(change)
                with patch("subprocess.run") as docker, self.assertRaises(MigrationError):
                    project.check_migrator()
                docker.assert_not_called()

    def test_migrator_rechecks_labels_owner_running_services_and_compose(self):
        project = self.migrator()
        for responses, code in [
            (["old"], "Метка"),
            (["version", "another"], "владельца"),
            (["version", "st", "running api"], "Остановите"),
            (["version", "st", "restarting migrate"], "Остановите"),
            (["version", "st", "paused learning"], "Остановите"),
            (["version", "st", "exited gateway"], "Конфигурация"),
        ]:
            with self.subTest(code=code, responses=responses), \
                    patch("infra.tenancy.monolith.project.execute", side_effect=responses), \
                    patch("infra.tenancy.monolith.project.settings", return_value=({},)), \
                    patch.object(project, "postgres", return_value=project.container), \
                    patch.object(project, "validate_container", return_value=project.address), \
                    self.assertRaisesRegex(MigrationError, code):
                project.check_migrator()

    def test_migrator_forwards_only_cluster_and_oid_and_suppresses_command_output(self):
        project = self.migrator()
        result = Mock(returncode=1, stderr=project._passwords["owner"], stdout=project._passwords["jobs"])
        with patch("subprocess.run", return_value=result) as process, self.assertRaises(MigrationError) as error:
            project.run_migrator("123", "456")
        self.assertEqual(process.call_args.args[0], [
            "docker", "compose", "run", "--rm", "--no-deps", "-T",
            "-e", "Database__TransferSystemId=123", "-e", "Database__TransferDatabaseOid=456", "migrate",
        ])
        options = process.call_args.kwargs
        self.assertEqual(options["cwd"], project.path)
        self.assertEqual(options["env"]["COMPOSE_REMOVE_ORPHANS"], "false")
        self.assertEqual(options["stdout"], subprocess.DEVNULL)
        self.assertEqual(options["stderr"], subprocess.DEVNULL)
        for value in project._passwords.values():
            self.assertNotIn(value, str(error.exception))

    def test_pool_limits_are_positive_and_belong_only_to_the_api(self):
        api = self.settings["api"]["environment"]
        api.update(Database__ApplicationPoolSize="48", Database__SystemPoolSize="24")
        self.assertEqual(profile(self.settings)[0], "sellevate_monolith")
        for key in ("Database__ApplicationPoolSize", "Database__SystemPoolSize"):
            for value in ("0", "-1", "3;Host=other", "2147483648", "number", ""):
                with self.subTest(key=key, value=value), self.assertRaises(MigrationError):
                    bad = copy.deepcopy(self.settings)
                    bad["api"]["environment"][key] = value
                    profile(bad)
            for service, alias in [("migrate", key), ("api", key.lower()), ("api", key.replace("__", ":"))]:
                with self.subTest(service=service, key=alias), self.assertRaises(MigrationError):
                    bad = copy.deepcopy(self.settings)
                    bad[service]["environment"][alias] = "16"
                    profile(bad)

    def test_passwords_pass_only_through_standard_input_and_do_not_leak_on_failure(self):
        project = Project.__new__(Project)
        project.database, project.users, project._passwords = profile(self.settings)
        project.container = "dummy"
        secrets = list(project._passwords.values())
        project.address = "172.20.0.2"
        result = Mock(returncode=1, stderr=" ".join(secrets).encode())
        with patch("subprocess.run", return_value=result) as process, self.assertRaises(MigrationError) as error:
            project.query("owner", ["SELECT 1"], create=True)
        for value in secrets:
            self.assertNotIn(value, " ".join(process.call_args.args[0]))
            self.assertNotIn(value, str(error.exception))
            self.assertIn(value.encode(), process.call_args.kwargs["input"])

    def test_explicit_mode_and_source_are_required_for_creation(self):
        for arguments in (["--a"], ["--apply"], ["--fresh"], ["--refresh", "--from-transfer", "/tmp"],
                          ["--migrate"], ["--migrate", "--fresh"], ["--apply", "--migrate", "--from-transfer", "/tmp"],
                          ["--apply", "--from-transfer", "/tmp", "--fresh"], ["--verify", "--apply"]):
            result = subprocess.run([ROOT / "scripts/prepare-monolith-access.sh", *arguments],
                                    stdout=subprocess.PIPE, stderr=subprocess.PIPE, check=False)
            self.assertEqual(result.returncode, 2)
